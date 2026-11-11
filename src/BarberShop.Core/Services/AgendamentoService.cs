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

// Web e API compartilham as regras de propriedade, preço e disponibilidade da agenda.
public sealed class AgendamentoService(AppDbContext context, TimeProvider timeProvider) : IAgendamentoService
{
    private static readonly TimeZoneInfo FusoHorario = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public async Task<IReadOnlyList<AgendamentoResponse>> ListarMeusAsync(int usuarioId, CancellationToken ct = default)
    {
        try
        {
            await ValidarUsuarioAtivoAsync(usuarioId, ct);
            // A listagem mantém o histórico completo, inclusive reservas canceladas.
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
            var usuario = await ValidarUsuarioAtivoAsync(usuarioId, ct);
            request = CompletarContato(request, usuario.Nome, usuario.Telefone);
            ValidarRequest(request);
            var barbeiro = await CarregarBarbeiroAtivoAsync(request.BarbeiroId, ct);
            var servico = await CarregarServicoAtivoAsync(request.ServicoId, ct);
            await ValidarDisponibilidadeAsync(request, servico.DuracaoMinutos, null, ct);

            // Dono vem da sessão ou da seleção Admin; preço e status são definidos no servidor.
            // Preço nulo preserva o significado "a consultar" do serviço.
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
                NomeCliente = request.NomeCliente!.Trim(),
                TelefoneCliente = request.TelefoneCliente!.Trim(),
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
            await ValidarUsuarioAtivoAsync(usuarioId, ct);
            var agendamento = await CarregarAgendamentoAsync(id, usuarioId, administrador, ct);
            ValidarAlteracao(agendamento);
            request = CompletarContato(request, agendamento.NomeCliente, agendamento.TelefoneCliente);
            ValidarRequest(request);
            var barbeiro = await CarregarBarbeiroAtivoAsync(request.BarbeiroId, ct);
            var servico = await CarregarServicoAtivoAsync(request.ServicoId, ct);
            await ValidarDisponibilidadeAsync(request, servico.DuracaoMinutos, id, ct);

            // Preserva dono e data de criação; recalcula o preço pelo serviço selecionado.
            agendamento.BarbeiroId = barbeiro.BarbeiroId;
            agendamento.Barbeiro = barbeiro;
            agendamento.ServicoId = servico.ServicoId;
            agendamento.Servico = servico;
            agendamento.DataHora = request.DataHora;
            agendamento.Status = "Confirmado";
            agendamento.ValorTotal = servico.Preco;
            agendamento.NomeCliente = request.NomeCliente!.Trim();
            agendamento.TelefoneCliente = request.TelefoneCliente!.Trim();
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
            // Repetir o cancelamento é inofensivo e mantém o histórico da reserva.
            if (string.Equals(agendamento.Status, "Cancelado", StringComparison.OrdinalIgnoreCase))
                return true;

            ValidarAlteracao(agendamento);
            agendamento.Status = "Cancelado";
            await context.SaveChangesAsync(ct);
            return true;
        }, ct);
    }

    private async Task<Usuario> ValidarUsuarioAtivoAsync(int usuarioId, CancellationToken ct)
    {
        var usuario = await context.Usuarios.AsNoTracking()
            .SingleOrDefaultAsync(u => u.UsuarioId == usuarioId && u.Ativo, ct);
        if (usuario is null)
            throw new RegraNegocioException(403, "O usuário não está ativo ou não tem acesso a esta operação.");
        return usuario;
    }

    private static AgendamentoRequest CompletarContato(AgendamentoRequest request, string nomePadrao, string telefonePadrao)
    {
        if (request is null)
            throw new RegraNegocioException(400, "Informe os dados do agendamento.");

        // Na criação, omissões usam o perfil; na edição, preservam o contato da reserva.
        return new AgendamentoRequest
        {
            ServicoId = request.ServicoId,
            BarbeiroId = request.BarbeiroId,
            DataHora = request.DataHora,
            NomeCliente = string.IsNullOrWhiteSpace(request.NomeCliente) ? nomePadrao : request.NomeCliente,
            TelefoneCliente = string.IsNullOrWhiteSpace(request.TelefoneCliente) ? telefonePadrao : request.TelefoneCliente,
            Observacoes = request.Observacoes
        };
    }

    private async Task<Agendamento> CarregarAgendamentoAsync(int id, int usuarioId, bool administrador, CancellationToken ct, bool rastrear = true)
    {
        IQueryable<Agendamento> query = context.Agendamentos;
        if (!rastrear)
            query = query.AsNoTracking();

        var agendamento = await query.Include(a => a.Servico).Include(a => a.Barbeiro)
            .SingleOrDefaultAsync(a => a.AgendamentoId == id, ct)
            ?? throw new RegraNegocioException(404, "Agendamento não encontrado.");

        // A entrada verifica o perfil Admin; este sinalizador não pertence ao DTO do cliente.
        if (!administrador && agendamento.UsuarioId != usuarioId)
            throw new RegraNegocioException(403, "Você não tem acesso a este agendamento.");

        return agendamento;
    }

    private async Task<Barbeiro> CarregarBarbeiroAtivoAsync(int barbeiroId, CancellationToken ct)
    {
        // A linha do barbeiro coordena gravações concorrentes, mesmo com a agenda vazia.
        // UPDLOCK/HOLDLOCK mantém o bloqueio até o fim da transação, antes de consultar o intervalo.
        // O EF parametriza o ID. SQLite testa as regras, mas não reproduz este bloqueio.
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
        // Validar aqui também protege chamadas da Web e outros consumidores sem ApiController.
        if (!Validator.TryValidateObject(request, new ValidationContext(request), erros, validateAllProperties: true))
            throw new RegraNegocioException(400, string.Join(" ", erros.Select(e => e.ErrorMessage)));

        if (string.IsNullOrWhiteSpace(request.NomeCliente) || string.IsNullOrWhiteSpace(request.TelefoneCliente))
            throw new RegraNegocioException(400, "Complete o nome e o telefone no cadastro ou no agendamento.");

        // Hora local de São Paulo, sem offset: não converter conforme o fuso do servidor.
        if (request.DataHora.Kind != DateTimeKind.Unspecified)
            throw new RegraNegocioException(400, "Informe data e hora locais de São Paulo, sem Z ou deslocamento UTC.");

        if (request.DataHora <= AgoraLocal())
            throw new RegraNegocioException(400, "O agendamento deve ser para uma data e hora futuras.");
    }

    private async Task ValidarDisponibilidadeAsync(AgendamentoRequest request, int duracaoMinutos, int? ignorarId, CancellationToken ct)
    {
        // A espera pelo bloqueio pode ter tornado a data passada; conferir novamente.
        if (request.DataHora <= AgoraLocal())
            throw new RegraNegocioException(400, "O agendamento deve ser para uma data e hora futuras.");

        // Evita estouro de DateTime ao somar a duração, sem impor um limite comercial.
        if (request.DataHora > DateTime.MaxValue.AddMinutes(-duracaoMinutos))
            throw new RegraNegocioException(400, "A data e a duração informadas ultrapassam o limite permitido.");

        var fim = request.DataHora.AddMinutes(duracaoMinutos);
        // Descarta reservas posteriores ao intervalo e o próprio ID durante a edição.
        // A soma em C# mantém a consulta compatível com SQL Server e SQLite.
        var agenda = await context.Agendamentos.AsNoTracking().Include(a => a.Servico)
            .Where(a => a.BarbeiroId == request.BarbeiroId && a.AgendamentoId != (ignorarId ?? 0) && a.DataHora < fim)
            .ToListAsync(ct);

        // Intervalos [início, fim) permitem 14:00–14:45 seguido de 14:45–15:15.
        // Com inícioExistente < fimNovo, há conflito se fimExistente > inícioNovo.
        // Cancelamentos mantêm o registro, mas liberam o horário.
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
        // Cancelados e concluídos não podem ser reabertos por uma remarcação.
        if (!string.Equals(agendamento.Status, "Confirmado", StringComparison.OrdinalIgnoreCase))
            throw new RegraNegocioException(409, "Somente agendamentos confirmados podem ser alterados ou cancelados.");
    }

    private async Task<T> ExecutarMutacaoAsync<T>(string operacao, Func<Task<T>> acao, CancellationToken ct)
    {
        IDbContextTransaction? transacao = null;
        try
        {
            // Consulta e gravação formam uma operação: Serializable preserva as leituras
            // até o commit, em conjunto com o bloqueio por barbeiro.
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
            // Não repetir a gravação automaticamente: o horário pode ter sido ocupado.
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
            // Sem commit, o descarte desfaz a gravação; em qualquer caso, libera os recursos.
            if (transacao is not null)
                await transacao.DisposeAsync();
        }
    }

    // O fuso da barbearia independe do servidor; o relógio injetado permite testes determinísticos.
    private DateTime AgoraLocal() => TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), FusoHorario).DateTime;

    // O DTO evita serializar entidades de navegação e dados internos do usuário.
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
