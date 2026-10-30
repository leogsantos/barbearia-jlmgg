using System.ComponentModel.DataAnnotations;
using System.Data;
using BarberShop.Contracts;
using BarberShop.Data;
using BarberShop.Models;
using BarberShop.Utils;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BarberShop.Services;

// Web e API usam este mesmo serviço para que preço, propriedade e disponibilidade
// não dependam da tela utilizada. Os controllers adaptam HTTP/JSON; as decisões
// que podem aceitar ou rejeitar uma reserva ficam concentradas aqui.
public sealed class AgendamentoService(AppDbContext context, TimeProvider timeProvider) : IAgendamentoService
{
    private static readonly TimeZoneInfo FusoHorario = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public async Task<IReadOnlyList<AgendamentoResponse>> ListarMeusAsync(int usuarioId, CancellationToken ct = default)
    {
        try
        {
            await ValidarUsuarioAtivoAsync(usuarioId, ct);
            // O Core devolve o histórico completo do proprietário, inclusive cancelamentos.
            // Uma tela pode escolher o que mostrar, mas essa escolha não apaga os registros
            // nem deve limitar o histórico disponibilizado para outros consumidores.
            var agendamentos = await context.Agendamentos.AsNoTracking()
                .Include(a => a.Servico)
                .Include(a => a.Barbeiro)
                .Where(a => a.UsuarioId == usuarioId)
                .OrderByDescending(a => a.DataHora)
                .ToListAsync(ct);

            return agendamentos.Select(Mapear).ToList();
        }
        catch (RegraNegocioException ex)
        {
            AppLogger.Warning($"Consulta dos agendamentos rejeitada. {ex.Message}");
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error("Falha ao consultar os agendamentos do usuário.", ex);
            throw;
        }
        finally
        {
            AppLogger.Debug("Consulta dos agendamentos finalizada.");
        }
    }

    public async Task<AgendamentoResponse> ObterAsync(int id, int usuarioId, bool administrador = false, CancellationToken ct = default)
    {
        try
        {
            await ValidarUsuarioAtivoAsync(usuarioId, ct);
            var agendamento = await CarregarAgendamentoAsync(id, usuarioId, administrador, ct, rastrear: false);
            return Mapear(agendamento);
        }
        catch (RegraNegocioException ex)
        {
            AppLogger.Warning($"Consulta do agendamento rejeitada. {ex.Message}");
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error("Falha ao consultar um agendamento.", ex);
            throw;
        }
        finally
        {
            AppLogger.Debug("Consulta do agendamento finalizada.");
        }
    }

    public Task<AgendamentoResponse> CriarAsync(int usuarioId, AgendamentoRequest request, CancellationToken ct = default)
        => ExecutarMutacaoAsync("criação de agendamento", async () =>
        {
            ValidarRequest(request);
            await ValidarUsuarioAtivoAsync(usuarioId, ct);
            var barbeiro = await CarregarBarbeiroAtivoAsync(request.BarbeiroId, ct);
            var servico = await CarregarServicoAtivoAsync(request.ServicoId, ct);
            await ValidarDisponibilidadeAsync(request, servico.DuracaoMinutos, null, ct);

            // O usuário vem da sessão ou da seleção autorizada do administrador. Preço e
            // status são obtidos no servidor: aceitar esses valores do formulário permitiria
            // forjar o dono, registrar outro valor ou criar uma reserva como concluída.
            // Preço nulo conserva o significado "a consultar" do cadastro do serviço.
            var agendamento = new Agendamento
            {
                UsuarioId = usuarioId,
                BarbeiroId = barbeiro.BarbeiroId,
                Barbeiro = barbeiro,
                ServicoId = servico.ServicoId,
                Servico = servico,
                DataHora = request.DataHora,
                Status = "Confirmado",
                ValorTotal = servico.Preco,
                NomeCliente = request.NomeCliente.Trim(),
                TelefoneCliente = request.TelefoneCliente.Trim(),
                Observacoes = request.Observacoes?.Trim(),
                DataCriacao = AgoraLocal()
            };

            context.Agendamentos.Add(agendamento);
            await context.SaveChangesAsync(ct);
            return Mapear(agendamento);
        }, ct);

    public Task<AgendamentoResponse> AtualizarAsync(int id, int usuarioId, AgendamentoRequest request, bool administrador = false, CancellationToken ct = default)
        => ExecutarMutacaoAsync("alteração de agendamento", async () =>
        {
            ValidarRequest(request);
            await ValidarUsuarioAtivoAsync(usuarioId, ct);
            var barbeiro = await CarregarBarbeiroAtivoAsync(request.BarbeiroId, ct);
            var agendamento = await CarregarAgendamentoAsync(id, usuarioId, administrador, ct);
            ValidarAlteracao(agendamento);
            var servico = await CarregarServicoAtivoAsync(request.ServicoId, ct);
            await ValidarDisponibilidadeAsync(request, servico.DuracaoMinutos, id, ct);

            // Alterar uma reserva não transfere seu proprietário nem recria sua data de
            // cadastro. O preço é recalculado com o serviço selecionado, inclusive quando
            // passa de um valor definido para "a consultar", ou no sentido contrário.
            agendamento.BarbeiroId = barbeiro.BarbeiroId;
            agendamento.Barbeiro = barbeiro;
            agendamento.ServicoId = servico.ServicoId;
            agendamento.Servico = servico;
            agendamento.DataHora = request.DataHora;
            agendamento.Status = "Confirmado";
            agendamento.ValorTotal = servico.Preco;
            agendamento.NomeCliente = request.NomeCliente.Trim();
            agendamento.TelefoneCliente = request.TelefoneCliente.Trim();
            agendamento.Observacoes = request.Observacoes?.Trim();

            await context.SaveChangesAsync(ct);
            return Mapear(agendamento);
        }, ct);

    public async Task CancelarAsync(int id, int usuarioId, bool administrador = false, CancellationToken ct = default)
    {
        await ExecutarMutacaoAsync("cancelamento de agendamento", async () =>
        {
            await ValidarUsuarioAtivoAsync(usuarioId, ct);
            var agendamento = await CarregarAgendamentoAsync(id, usuarioId, administrador, ct);
            // A repetição do pedido pode acontecer após uma resposta perdida na rede.
            // Cancelar novamente é inofensivo; remover a linha destruiria o histórico
            // e impediria distinguir uma reserva cancelada de uma reserva inexistente.
            if (string.Equals(agendamento.Status, "Cancelado", StringComparison.OrdinalIgnoreCase))
                return true;

            ValidarAlteracao(agendamento);
            agendamento.Status = "Cancelado";
            await context.SaveChangesAsync(ct);
            return true;
        }, ct);
    }

    private async Task ValidarUsuarioAtivoAsync(int usuarioId, CancellationToken ct)
    {
        if (usuarioId <= 0 || !await context.Usuarios.AsNoTracking().AnyAsync(u => u.UsuarioId == usuarioId && u.Ativo, ct))
            throw new RegraNegocioException(403, "O usuário não está ativo ou não tem acesso a esta operação.");
    }

    private async Task<Agendamento> CarregarAgendamentoAsync(int id, int usuarioId, bool administrador, CancellationToken ct, bool rastrear = true)
    {
        IQueryable<Agendamento> query = context.Agendamentos;
        if (!rastrear)
            query = query.AsNoTracking();

        var agendamento = await query.Include(a => a.Servico).Include(a => a.Barbeiro)
            .SingleOrDefaultAsync(a => a.AgendamentoId == id, ct)
            ?? throw new RegraNegocioException(404, "Agendamento não encontrado.");

        // O sinalizador administrativo só pode ser informado por uma camada que já
        // verificou o perfil da sessão. Ele não faz parte do DTO recebido do cliente.
        // Nos fluxos comuns, conhecer um ID não autoriza acessar a reserva de outro usuário.
        if (!administrador && agendamento.UsuarioId != usuarioId)
            throw new RegraNegocioException(403, "Você não tem acesso a este agendamento.");

        return agendamento;
    }

    private async Task<Barbeiro> CarregarBarbeiroAtivoAsync(int barbeiroId, CancellationToken ct)
    {
        // Duas requisições podem consultar a mesma agenda ainda vazia antes de gravar.
        // No SQL Server, a linha do barbeiro é o ponto comum usado para coordenar essas
        // gravações: UPDLOCK obtém o bloqueio de atualização e HOLDLOCK o mantém até o
        // fim da transação. Assim, criação e remarcação para esse barbeiro aguardam a
        // decisão anterior antes de verificar o intervalo. Os parâmetros continuam
        // parametrizados pelo EF; o ID nunca é concatenado como SQL recebido do usuário.
        // O caminho SQLite permite testar as regras, mas não reproduz esses bloqueios.
        var query = context.Database.IsSqlServer()
            ? context.Barbeiros.FromSqlInterpolated($"SELECT * FROM [Barbeiro] WITH (UPDLOCK, HOLDLOCK) WHERE [BarbeiroId] = {barbeiroId}")
            : context.Barbeiros.AsQueryable();

        var barbeiro = await query.SingleOrDefaultAsync(b => b.BarbeiroId == barbeiroId, ct)
            ?? throw new RegraNegocioException(404, "Barbeiro não encontrado.");

        if (!barbeiro.Ativo)
            throw new RegraNegocioException(400, "O barbeiro selecionado não está ativo.");

        return barbeiro;
    }

    private async Task<Servico> CarregarServicoAtivoAsync(int servicoId, CancellationToken ct)
    {
        var servico = await context.Servicos.Include(s => s.Categoria)
            .SingleOrDefaultAsync(s => s.ServicoId == servicoId, ct)
            ?? throw new RegraNegocioException(404, "Serviço não encontrado.");

        if (!servico.Ativo || servico.Categoria is null || !servico.Categoria.Ativo)
            throw new RegraNegocioException(400, "O serviço e sua categoria precisam estar ativos.");

        if (servico.DuracaoMinutos <= 0)
            throw new RegraNegocioException(400, "O serviço precisa ter duração maior que zero.");

        return servico;
    }

    private void ValidarRequest(AgendamentoRequest request)
    {
        if (request is null)
            throw new RegraNegocioException(400, "Informe os dados do agendamento.");

        var erros = new List<ValidationResult>();
        // A validação também pertence ao serviço porque ele é chamado pela Web e pode
        // ser utilizado fora de um controller marcado como ApiController. Confiar apenas
        // no model binding deixaria um consumidor interno passar por regras diferentes.
        if (!Validator.TryValidateObject(request, new ValidationContext(request), erros, validateAllProperties: true))
            throw new RegraNegocioException(400, string.Join(" ", erros.Select(e => e.ErrorMessage)));

        // O contrato usa hora local de São Paulo, sem deslocamento. Rejeitamos datas
        // marcadas como UTC/Local para não converter silenciosamente pelo fuso do servidor;
        // o mesmo texto precisa representar o mesmo horário em qualquer ambiente.
        if (request.DataHora.Kind != DateTimeKind.Unspecified)
            throw new RegraNegocioException(400, "Informe data e hora locais de São Paulo, sem Z ou deslocamento UTC.");

        if (request.DataHora <= AgoraLocal())
            throw new RegraNegocioException(400, "O agendamento deve ser para uma data e hora futuras.");
    }

    private async Task ValidarDisponibilidadeAsync(AgendamentoRequest request, int duracaoMinutos, int? ignorarId, CancellationToken ct)
    {
        // A espera pelo bloqueio pode ter consumido o tempo que faltava para a reserva.
        // Conferimos novamente a futuridade depois de carregar as referências e antes
        // de decidir pela disponibilidade, sem criar uma antecedência mínima artificial.
        if (request.DataHora <= AgoraLocal())
            throw new RegraNegocioException(400, "O agendamento deve ser para uma data e hora futuras.");

        // Verificamos o limite antes da soma para que uma data válida isoladamente não
        // provoque estouro ao acrescentar a duração. Isso não impõe um teto comercial à
        // duração: trata apenas o limite representável pelo tipo DateTime.
        if (request.DataHora > DateTime.MaxValue.AddMinutes(-duracaoMinutos))
            throw new RegraNegocioException(400, "A data e a duração informadas ultrapassam o limite permitido.");

        var fim = request.DataHora.AddMinutes(duracaoMinutos);
        // Um agendamento que começa no fim ou depois do novo intervalo já pode ser
        // descartado. Na edição, o próprio ID fica fora da consulta para que a reserva
        // não seja confundida com uma concorrente ao manter ou ajustar seu horário.
        // A soma das durações é feita em C# para manter a comparação portável entre
        // SQL Server e SQLite, sem depender de funções de data específicas do provedor.
        var agenda = await context.Agendamentos.AsNoTracking().Include(a => a.Servico)
            .Where(a => a.BarbeiroId == request.BarbeiroId && a.AgendamentoId != (ignorarId ?? 0) && a.DataHora < fim)
            .ToListAsync(ct);

        // Usamos intervalos semifechados [início, fim): 14:00–14:45 e 14:45–15:15
        // são horários contíguos válidos. Como a consulta já garantiu inícioExistente <
        // fimNovo, resta verificar fimExistente > inícioNovo. Essa comparação também
        // detecta uma nova reserva que comece antes e avance sobre uma já existente.
        // Cancelamentos conservam o registro, mas deixam de ocupar a agenda.
        foreach (var existente in agenda.Where(a => !string.Equals(a.Status, "Cancelado", StringComparison.OrdinalIgnoreCase)))
        {
            var duracaoExistente = existente.Servico?.DuracaoMinutos ?? 0;
            if (duracaoExistente <= 0 || existente.DataHora > DateTime.MaxValue.AddMinutes(-duracaoExistente))
                throw new RegraNegocioException(409, "Há um agendamento com duração inconsistente na agenda do barbeiro.");

            if (existente.DataHora.AddMinutes(duracaoExistente) > request.DataHora)
                throw new RegraNegocioException(409, "O barbeiro já possui um agendamento nesse intervalo.");
        }
    }

    private static void ValidarAlteracao(Agendamento agendamento)
    {
        // Reagendar não reativa um cancelamento e não reabre um atendimento concluído.
        // O caso idempotente de cancelar algo já cancelado é tratado antes desta regra.
        if (!string.Equals(agendamento.Status, "Confirmado", StringComparison.OrdinalIgnoreCase))
            throw new RegraNegocioException(409, "Somente agendamentos confirmados podem ser alterados ou cancelados.");
    }

    private async Task<T> ExecutarMutacaoAsync<T>(string operacao, Func<Task<T>> acao, CancellationToken ct)
    {
        IDbContextTransaction? transacao = null;
        try
        {
            // Consultar a disponibilidade e salvar precisam formar uma única operação.
            // No SQL Server, Serializable mantém a consistência das leituras até o commit;
            // o bloqueio por barbeiro coordena os pedidos que disputam o mesmo profissional.
            // A transação simples do SQLite serve à verificação funcional nos testes e não
            // constitui uma prova de concorrência equivalente ao ambiente SQL Server.
            transacao = context.Database.IsSqlServer()
                ? await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct)
                : await context.Database.BeginTransactionAsync(ct);

            var resultado = await acao();
            await transacao.CommitAsync(ct);
            AppLogger.Info($"Operação concluída: {operacao}.");
            return resultado;
        }
        catch (RegraNegocioException ex)
        {
            AppLogger.Warning($"Operação rejeitada: {operacao}. {ex.Message}");
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            AppLogger.Error($"Conflito durante {operacao}.", ex);
            throw new RegraNegocioException(409, "A agenda foi alterada por outra operação. Atualize os dados e tente novamente.");
        }
        catch (SqlException ex) when (ex.Number is 1205 or 1222 or 2601 or 2627)
        {
            // Uma disputa no banco pode exigir que o cliente consulte novamente a agenda.
            // Não repetimos a gravação automaticamente, pois o horário pode ter sido ocupado
            // e a decisão deve passar outra vez pela verificação de disponibilidade.
            AppLogger.Error($"Conflito no banco durante {operacao}.", ex);
            throw new RegraNegocioException(409, "A agenda foi alterada por outra operação. Atualize os dados e tente novamente.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && sql.Number is 1205 or 1222 or 2601 or 2627)
        {
            AppLogger.Error($"Conflito de persistência durante {operacao}.", ex);
            throw new RegraNegocioException(409, "A agenda foi alterada por outra operação. Atualize os dados e tente novamente.");
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Falha durante {operacao}.", ex);
            throw;
        }
        finally
        {
            // Descartar a transação libera os recursos e desfaz a gravação quando o fluxo
            // não chegou ao commit. O finally também executa em erro de negócio, falha de
            // persistência ou cancelamento da requisição, preservando o dado anterior.
            if (transacao is not null)
                await transacao.DisposeAsync();
        }
    }

    // O relógio é injetado para controlar o tempo nos testes. A conversão usa o fuso da
    // barbearia, evitando que DateTime.Now altere a regra conforme a máquina que hospeda a API.
    private DateTime AgoraLocal() => TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), FusoHorario).DateTime;

    // O resultado contém somente os dados de agenda necessários aos consumidores. Não
    // serializamos as entidades de navegação, que poderiam incluir campos de usuário
    // sem relação com a reserva, nem expomos uma entidade rastreada para edição externa.
    private static AgendamentoResponse Mapear(Agendamento agendamento) => new()
    {
        AgendamentoId = agendamento.AgendamentoId,
        UsuarioId = agendamento.UsuarioId,
        ServicoId = agendamento.ServicoId,
        Servico = agendamento.Servico?.Nome ?? string.Empty,
        BarbeiroId = agendamento.BarbeiroId,
        Barbeiro = agendamento.Barbeiro?.Nome ?? string.Empty,
        DataHora = DateTime.SpecifyKind(agendamento.DataHora, DateTimeKind.Unspecified),
        Status = agendamento.Status,
        ValorTotal = agendamento.ValorTotal,
        NomeCliente = agendamento.NomeCliente,
        TelefoneCliente = agendamento.TelefoneCliente,
        Observacoes = agendamento.Observacoes
    };
}
