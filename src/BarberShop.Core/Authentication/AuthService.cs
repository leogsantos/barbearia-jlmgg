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

// API e MVC usam a mesma regra para que mudar a forma de acesso não mude as
// garantias sobre cadastro, senha e recuperação. O relógio é uma dependência:
// os testes conseguem atravessar o vencimento sem esperar quinze minutos reais.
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
            // O PasswordHasher guarda salt e parâmetros junto do hash. Não precisamos
            // criar uma criptografia própria nem guardar a senha para compará-la depois.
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
                // A base antiga guardava texto. Só convertemos essa conta depois de
                // comprovar sua senha; um hash reconhecido nunca entra neste caminho.
                // SHA-256 aqui serve apenas para comparar dois buffers de tamanho fixo,
                // em tempo constante. A senha persistida será protegida pelo PasswordHasher.
                // Este trecho deve sair após a conversão controlada das contas restantes.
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
            // Os registros são pequenos e o limite é por conta: um pedido por minuto
            // e cinco por hora. A comparação das datas fica em memória para manter
            // o mesmo comportamento no SQL Server e no SQLite usado nos testes.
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
            // O índice permite somente um código não utilizado por usuário. Primeiro
            // invalidamos o anterior e persistimos essa mudança; inserir o novo antes
            // disso poderia violar o índice por causa da ordem dos comandos do EF.
            if (anteriores.Count > 0)
                await db.SaveChangesAsync(ct);

            // O gerador criptográfico evita códigos previsíveis. Mesmo com apenas seis
            // dígitos, a base recebe um hash com salt; o valor legível existe só no envio.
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
                // Uma falha SMTP não pode virar um oráculo de e-mails cadastrados.
                // Mantemos a resposta genérica e invalidamos o código que não conseguimos
                // entregar. O cancelamento da requisição continua sendo propagado.
                AppLogger.Error("Envio da recuperação de senha indisponível; código invalidado.");
                registro.UtilizadoEmUtc = agora;
                registro.Versao = Guid.NewGuid();
                await db.SaveChangesAsync(ct);
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            // Outra requisição já alterou o código. Não repetimos o envio, nem indicamos
            // ao cliente se a conta existia ou qual operação venceu a concorrência.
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
            // No instante exato do vencimento ele já é inválido. O registro também
            // não volta a valer se o cliente reenviar o mesmo código depois do consumo.
            if (registro is null || registro.ExpiraEmUtc <= agora || registro.Tentativas >= MaximoTentativas)
                throw new RegraNegocioException(400, ErroCodigo);

            registro.Tentativas++;
            // A versão participa do WHERE gerado pelo EF. Dois pedidos que leram a
            // mesma versão não podem ambos consumi-la nem sobrescrever seu contador.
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
            // Senha e consumo são gravados juntos. Se a versão do código mudou entre
            // a leitura e o salvamento, a transação do SaveChanges desfaz também a senha.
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

    // O código também é vinculado ao endereço de destino. Se um administrador
    // alterar o e-mail enquanto o SMTP está enviando, o código destinado ao endereço
    // antigo não passa a recuperar a conta pelo endereço novo. Não exige coluna extra.
    private static string VincularCodigoAoEmail(string email, string codigo) =>
        $"recuperacao:{NormalizarEmail(email)}:{codigo}";

    private async Task<bool> AtualizarHashSemSobrescreverAsync(Usuario usuario, string senha, CancellationToken ct)
    {
        var senhaAnterior = usuario.Senha;
        var novoHash = passwordHasher.HashPassword(usuario, senha);
        // Calcular o hash pode demorar. Uma recuperação pode ter trocado a senha nesse
        // intervalo; nesse caso, este login antigo não tem permissão para revertê-la.
        // A condição e a escrita acontecem no mesmo UPDATE, sem uma janela entre elas.
        var atualizados = await db.Usuarios
            .Where(u => u.UsuarioId == usuario.UsuarioId && u.Senha == senhaAnterior && u.Ativo)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.Senha, novoHash), ct);
        if (atualizados != 1)
            return false;

        // ExecuteUpdate não sincroniza o rastreador. Atualizamos somente a propriedade
        // escrita e seu valor original, para um SaveChanges posterior não reenviar a
        // credencial antiga. Não recarregamos o usuário: uma senha redefinida logo após
        // o UPDATE deve invalidar esta sessão, e não virar o marcador deste login.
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
        // A versão atual do Identity tem este prefixo. Mesmo um valor danificado
        // continua sendo tratado como hash, sem permitir login usando o próprio hash.
        // A leitura do cabeçalho binário também reconhece o formato antigo do Identity.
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
