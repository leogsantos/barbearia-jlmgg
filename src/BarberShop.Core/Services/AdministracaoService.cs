using System.ComponentModel.DataAnnotations;
using System.Data;
using BarberShop.Contracts;
using BarberShop.Data;
using BarberShop.Models;
using BarberShop.Utils;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Services;

public sealed class AdministracaoService(AppDbContext context, TimeProvider timeProvider)
{
    /// <summary>
    /// Cria o serviço dentro de uma categoria disponível para uso.
    /// A autorização de administrador já deve ter ocorrido na entrada da aplicação.
    /// </summary>
    public async Task<ServicoAdministracaoResponse> CriarServicoAsync(CriarServicoRequest request, CancellationToken ct = default)
    {
        Validar(request);
        try
        {
            // Validar apenas o número da categoria não basta: ela precisa existir
            // e estar ativa. Isso evita gravar um serviço que não deveria ser oferecido.
            if (!await context.CategoriaServicos.AnyAsync(c => c.CategoriaServicoId == request.CategoriaServicoId && c.Ativo, ct))
                throw new RegraNegocioException(400, "Selecione uma categoria ativa.");
            var servico = new Servico
            {
                CategoriaServicoId = request.CategoriaServicoId, Nome = request.Nome.Trim(),
                // Preço nulo tem significado no domínio: o valor fica "A consultar".
                // Não substituímos null por zero, que indicaria um serviço gratuito.
                Preco = request.Preco, DuracaoMinutos = request.DuracaoMinutos, Ativo = true
            };
            context.Servicos.Add(servico);
            await context.SaveChangesAsync(ct);
            return new(servico.ServicoId, servico.CategoriaServicoId, servico.Nome, servico.Preco, servico.DuracaoMinutos);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Cadastro administrativo de serviço não concluído.", ex);
            throw;
        }
        finally { AppLogger.Debug("Cadastro administrativo de serviço finalizado."); }
    }

    public async Task<BarbeiroAdministracaoResponse> CriarBarbeiroAsync(CriarBarbeiroRequest request, CancellationToken ct = default)
    {
        Validar(request);
        try
        {
            // O banco gera o ID e o novo cadastro começa ativo. Esses valores não
            // precisam ser confiados ao JSON recebido do cliente.
            var barbeiro = new Barbeiro
            {
                Nome = request.Nome.Trim(), Iniciais = request.Iniciais.Trim(),
                Telefone = request.Telefone?.Trim(), Email = request.Email?.Trim(), Ativo = true
            };
            context.Barbeiros.Add(barbeiro);
            await context.SaveChangesAsync(ct);
            return new(barbeiro.BarbeiroId, barbeiro.Nome, barbeiro.Iniciais, barbeiro.Telefone, barbeiro.Email);
        }
        catch (Exception ex)
        {
            AppLogger.Error("Cadastro administrativo de barbeiro não concluído.", ex);
            throw;
        }
        finally { AppLogger.Debug("Cadastro administrativo de barbeiro finalizado."); }
    }

    public async Task AtualizarUsuarioAsync(int id, AtualizarUsuarioRequest request, CancellationToken ct = default)
    {
        try
        {
            var dados = new AtualizarUsuarioRequest
            {
                Nome = (request.Nome ?? string.Empty).Trim(),
                Email = (request.Email ?? string.Empty).Trim().ToLowerInvariant(),
                Telefone = (request.Telefone ?? string.Empty).Trim(),
                Ativo = request.Ativo
            };
            Validar(dados);
            var usuario = await context.Usuarios.FindAsync([id], ct)
                ?? throw new RegraNegocioException(404, "Usuário não encontrado.");
            if (await context.Usuarios.AnyAsync(u => u.UsuarioId != id && u.Email.ToLower() == dados.Email, ct))
                throw new RegraNegocioException(409, "Este e-mail já está cadastrado.");

            if (usuario.Email != dados.Email || (usuario.Ativo && !dados.Ativo))
                await InvalidarRecuperacaoAsync(id, ct);

            // Atualizar só estes campos preserva uma senha redefinida em outra requisição.
            usuario.Nome = dados.Nome;
            usuario.Email = dados.Email;
            usuario.Telefone = dados.Telefone;
            usuario.Ativo = dados.Ativo;
            await context.SaveChangesAsync(ct);
        }
        catch (RegraNegocioException)
        {
            throw;
        }
        catch (DbUpdateException ex)
        {
            AppLogger.Error("Não foi possível persistir a edição administrativa de usuário.", ex);
            throw new RegraNegocioException(409, "Não foi possível salvar. Confirme os dados e tente novamente.");
        }
        catch (Exception ex)
        {
            AppLogger.Error("Falha ao editar usuário na administração.", ex);
            throw;
        }
        finally { AppLogger.Debug("Edição administrativa de usuário finalizada."); }
    }

    public async Task ExcluirUsuarioAsync(int id, CancellationToken ct = default)
    {
        try
        {
            // O relacionamento legado usa Cascade: a consulta e a exclusão precisam
            // compartilhar a transação para não apagar uma reserva criada em paralelo.
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var usuario = await context.Usuarios.FindAsync([id], ct)
                ?? throw new RegraNegocioException(404, "Usuário não encontrado.");
            if (await context.Agendamentos.AnyAsync(a => a.UsuarioId == id, ct))
                throw new RegraNegocioException(409, "Este usuário possui agendamentos. Desative-o na edição para preservar o histórico.");
            context.Usuarios.Remove(usuario);
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (RegraNegocioException)
        {
            throw;
        }
        catch (DbUpdateException ex)
        {
            AppLogger.Warning("Exclusão administrativa impedida por vínculos do usuário.");
            AppLogger.Error("Não foi possível excluir o usuário vinculado.", ex);
            throw new RegraNegocioException(409, "Este usuário possui registros vinculados. Desative-o para preservar o histórico.");
        }
        catch (Exception ex)
        {
            AppLogger.Error("Falha ao excluir usuário na administração.", ex);
            throw;
        }
        finally { AppLogger.Debug("Exclusão administrativa de usuário finalizada."); }
    }

    private async Task InvalidarRecuperacaoAsync(int usuarioId, CancellationToken ct)
    {
        // Códigos do endereço antigo e de contas desativadas não podem continuar válidos.
        var registros = await context.Set<PasswordResetCode>()
            .Where(c => c.UsuarioId == usuarioId && c.UtilizadoEmUtc == null).ToListAsync(ct);
        foreach (var registro in registros)
        {
            registro.UtilizadoEmUtc = timeProvider.GetUtcNow();
            registro.Versao = Guid.NewGuid();
        }
    }

    private static void Validar(object request)
    {
        // A API já valida o DTO, mas o Core pode ser chamado por outra entrada.
        // Repetir a validação na fronteira do serviço mantém suas condições de uso.
        var resultados = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), resultados, true))
            throw new RegraNegocioException(400, "Dados do cadastro inválidos.");
    }
}
