using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BarberShop.Data;
using BarberShop.Models;
using BarberShop.Services;
using BarberShop.Utils;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Authentication;

// Cadastro, senha e recuperação seguem as mesmas regras na Web e na API.
public sealed class AuthService(
    AppDbContext db,
    IPasswordHasher<Usuario> passwordHasher,
    IEmailSender emailSender,
    TimeProvider timeProvider) : IAuthService
{
    private const int MaximoTentativas = 5;
    private const string ErroCodigo = "Código inválido ou expirado. Solicite um novo código.";

    public async Task<Usuario> RegistrarAsync(string nome, string email, string telefone, string senha, CancellationToken ct = default)
    {
        try
        {
            nome = (nome ?? string.Empty).Trim();
            telefone = (telefone ?? string.Empty).Trim();
            email = NormalizarEmail(email);
            if (nome.Length is < 2 or > 100)
                throw new RegraNegocioException(400, "O nome deve conter entre 2 e 100 caracteres.");
            ValidarEmail(email);
            if (telefone.Length is < 8 or > 20)
                throw new RegraNegocioException(400, "Informe um telefone válido, com até 20 caracteres.");
            ValidarSenha(senha);
            if (await db.Usuarios.AnyAsync(u => u.Email.ToLower() == email, ct))
                throw new RegraNegocioException(409, "Este e-mail já está cadastrado.");

            var usuario = new Usuario
            {
                Nome = nome,
                Email = email,
                Telefone = telefone,
                TipoUsuario = "Cliente",
                Ativo = true,
                DataCadastro = timeProvider.GetUtcNow().UtcDateTime
            };
            // O PasswordHasher inclui salt e parâmetros no hash armazenado.
            usuario.Senha = passwordHasher.HashPassword(usuario, senha);
            db.Usuarios.Add(usuario);
            await db.SaveChangesAsync(ct);
            return usuario;
        }
        catch (DbUpdateException)
        {
            AppLogger.Error("Não foi possível persistir o cadastro de usuário.");
            throw new RegraNegocioException(409, "Não foi possível concluir o cadastro. Confirme os dados informados.");
        }
        catch (Exception)
        {
            AppLogger.Error("Cadastro de usuário não concluído.");
            throw;
        }
        finally
        {
            AppLogger.Debug("Operação de cadastro finalizada.");
        }
    }

    public async Task<Usuario?> AutenticarAsync(string email, string senha, CancellationToken ct = default)
    {
        try
        {
            email = NormalizarEmail(email);
            if (email.Length is 0 or > 150 || string.IsNullOrEmpty(senha) || senha.Length > 128)
                return null;

            var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.Ativo, ct);
            if (usuario is null)
                return null;

            if (EhHashIdentity(usuario.Senha))
            {
                var resultado = passwordHasher.VerifyHashedPassword(usuario, usuario.Senha, senha);
                if (resultado == PasswordVerificationResult.Failed)
                    return null;
                if (resultado == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    if (!await AtualizarHashSemSobrescreverAsync(usuario, senha, ct))
                        return null;
                }
            }
            else
            {
                // Contas legadas só são convertidas após senha correta; hashes não entram aqui.
                // SHA-256 permite a comparação em tempo constante, mas a gravação usa PasswordHasher.
                // Retirar esta compatibilidade após converter as contas restantes.
                var esperado = SHA256.HashData(Encoding.UTF8.GetBytes(usuario.Senha));
                var recebido = SHA256.HashData(Encoding.UTF8.GetBytes(senha));
                if (!CryptographicOperations.FixedTimeEquals(esperado, recebido))
                    return null;
                if (!await AtualizarHashSemSobrescreverAsync(usuario, senha, ct))
                    return null;
            }

            return usuario;
        }
        catch (FormatException)
        {
            AppLogger.Warning("Credencial armazenada em formato inválido; autenticação rejeitada.");
            return null;
        }
        catch (Exception)
        {
            AppLogger.Error("Falha na operação de autenticação.");
            throw;
        }
        finally
        {
            AppLogger.Debug("Operação de autenticação finalizada.");
        }
    }

    public async Task SolicitarRedefinicaoAsync(string email, CancellationToken ct = default)
    {
        try
        {
            email = NormalizarEmail(email);
            if (email.Length is 0 or > 150)
                return;
            var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.Ativo, ct);
            if (usuario is null)
                return;

            var agora = timeProvider.GetUtcNow();
            // Limite por conta: um pedido por minuto e cinco por hora.
            // Comparar as datas em memória mantém a consulta compatível com SQLite.
            var recentes = await db.Set<PasswordResetCode>().Where(c => c.UsuarioId == usuario.UsuarioId)
                .OrderByDescending(c => c.Id).Take(20).ToListAsync(ct);
            if (recentes.Any(c => c.CriadoEmUtc > agora.AddMinutes(-1)) ||
                recentes.Count(c => c.CriadoEmUtc > agora.AddHours(-1)) >= 5)
                return;

            var anteriores = recentes.Where(c => c.UtilizadoEmUtc is null).ToList();
            foreach (var anterior in anteriores)
            {
                anterior.UtilizadoEmUtc = agora;
                anterior.Versao = Guid.NewGuid();
            }
            // Persistir a invalidação antes da inserção evita violar o índice de código único.
            if (anteriores.Count > 0)
                await db.SaveChangesAsync(ct);

            // O código é aleatório; seu valor legível vai ao e-mail e o banco recebe o hash.
            var codigo = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
            var registro = new PasswordResetCode
            {
                UsuarioId = usuario.UsuarioId,
                CodigoHash = passwordHasher.HashPassword(usuario, VincularCodigoAoEmail(usuario.Email, codigo)),
                CriadoEmUtc = agora,
                ExpiraEmUtc = agora.AddMinutes(15)
            };
            db.Set<PasswordResetCode>().Add(registro);
            await db.SaveChangesAsync(ct);

            try
            {
                await emailSender.EnviarAsync(usuario.Email, "Redefinição de senha — Barbearia JLMGG",
                    $"Código: {codigo}\n\nEste código expira em 15 minutos e pode ser usado uma única vez.\n" +
                    "Se você não solicitou esta alteração, desconsidere esta mensagem.", ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // Invalidar o código sem revelar se a conta existe quando o SMTP falha.
                AppLogger.Error("Envio da recuperação de senha indisponível; código invalidado.");
                registro.UtilizadoEmUtc = agora;
                registro.Versao = Guid.NewGuid();
                await db.SaveChangesAsync(ct);
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            // Outra requisição alterou o código; manter a resposta pública genérica.
            AppLogger.Warning("Solicitação de recuperação concorrente rejeitada.");
        }
        catch (DbUpdateException)
        {
            AppLogger.Error("Solicitação de recuperação não persistida.");
        }
        catch (Exception)
        {
            AppLogger.Error("Solicitação de recuperação não concluída.");
            throw;
        }
        finally
        {
            AppLogger.Debug("Solicitação de recuperação finalizada.");
        }
    }

    public async Task RedefinirSenhaAsync(string email, string codigo, string novaSenha, CancellationToken ct = default)
    {
        try
        {
            ValidarSenha(novaSenha);
            email = NormalizarEmail(email);
            codigo = (codigo ?? string.Empty).Trim();
            var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.Ativo, ct);
            if (usuario is null)
                throw new RegraNegocioException(400, ErroCodigo);

            var registros = await db.Set<PasswordResetCode>().Where(c => c.UsuarioId == usuario.UsuarioId)
                .OrderByDescending(c => c.Id).Take(20).ToListAsync(ct);
            var registro = registros.FirstOrDefault(c => c.UtilizadoEmUtc is null);
            var agora = timeProvider.GetUtcNow();
            // O código já é inválido no instante do vencimento e depois do consumo.
            if (registro is null || registro.ExpiraEmUtc <= agora || registro.Tentativas >= MaximoTentativas)
                throw new RegraNegocioException(400, ErroCodigo);

            registro.Tentativas++;
            // O token de concorrência impede dois pedidos de consumir a mesma versão.
            registro.Versao = Guid.NewGuid();
            var formatoValido = codigo.Length == 6 && codigo.All(c => c is >= '0' and <= '9');
            var resultado = formatoValido
                ? passwordHasher.VerifyHashedPassword(usuario, registro.CodigoHash, VincularCodigoAoEmail(usuario.Email, codigo))
                : PasswordVerificationResult.Failed;
            if (resultado == PasswordVerificationResult.Failed)
            {
                if (registro.Tentativas >= MaximoTentativas)
                    registro.UtilizadoEmUtc = agora;
                await db.SaveChangesAsync(ct);
                throw new RegraNegocioException(400, ErroCodigo);
            }

            registro.UtilizadoEmUtc = agora;
            usuario.Senha = passwordHasher.HashPassword(usuario, novaSenha);
            // SaveChanges grava senha e consumo juntos; conflito de versão desfaz ambos.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            AppLogger.Warning("Código de recuperação já utilizado ou alterado por outra solicitação.");
            throw new RegraNegocioException(400, ErroCodigo);
        }
        catch (Exception)
        {
            AppLogger.Error("Redefinição de senha não concluída.");
            throw;
        }
        finally
        {
            AppLogger.Debug("Redefinição de senha finalizada.");
        }
    }

    private static string NormalizarEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    // Vincular ao destinatário impede reutilizar o código depois de alterar o e-mail.
    private static string VincularCodigoAoEmail(string email, string codigo) =>
        $"recuperacao:{NormalizarEmail(email)}:{codigo}";

    private async Task<bool> AtualizarHashSemSobrescreverAsync(Usuario usuario, string senha, CancellationToken ct)
    {
        var senhaAnterior = usuario.Senha;
        var novoHash = passwordHasher.HashPassword(usuario, senha);
        // A condição no UPDATE impede o rehash de sobrescrever uma redefinição concorrente.
        var atualizados = await db.Usuarios
            .Where(u => u.UsuarioId == usuario.UsuarioId && u.Senha == senhaAnterior && u.Ativo)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.Senha, novoHash), ct);
        if (atualizados != 1)
            return false;

        // ExecuteUpdate não sincroniza o rastreador. Atualizar os dois valores evita
        // regravar a senha antiga. Não recarregar: uma redefinição posterior deve invalidar este login.
        var propriedade = db.Entry(usuario).Property(u => u.Senha);
        propriedade.CurrentValue = novoHash;
        propriedade.OriginalValue = novoHash;
        propriedade.IsModified = false;
        return true;
    }

    private static void ValidarEmail(string email)
    {
        if (email.Length > 150 || !new EmailAddressAttribute().IsValid(email) || string.IsNullOrWhiteSpace(email))
            throw new RegraNegocioException(400, "Informe um e-mail válido, com até 150 caracteres.");
    }

    private static void ValidarSenha(string senha)
    {
        if (string.IsNullOrWhiteSpace(senha) || senha.Length is < 8 or > 128)
            throw new RegraNegocioException(400, "A senha deve conter entre 8 e 128 caracteres.");
    }

    private static bool EhHashIdentity(string valor)
    {
        // Reconhecer hashes atuais e antigos impede compará-los como senhas legadas.
        if (valor.StartsWith("AQAAAA", StringComparison.Ordinal))
            return true;
        try
        {
            var bytes = Convert.FromBase64String(valor);
            return bytes.Length >= 49 && bytes[0] is 0 or 1;
        }
        catch (FormatException)
        {
            AppLogger.Debug("Credencial legada identificada para conversão após autenticação.");
            return false;
        }
    }
}
