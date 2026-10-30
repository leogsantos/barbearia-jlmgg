using BarberShop.Authentication;
using BarberShop.Data;
using BarberShop.Services;
using BarberShop.Utils;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;

namespace BarberShop.Controllers;

// A sessão é por cookie no MVC. Só as ações de entrada, cadastro e recuperação
// liberam acesso anônimo; consultar dados da sessão exige autenticação válida.
[Authorize]
public class AccountController(AppDbContext db, IAuthService authService) : Controller
{
    private const string MensagemRecuperacao = "Se houver uma conta ativa para este e-mail, enviaremos as instruções de recuperação.";

    [AllowAnonymous, HttpGet]
    public IActionResult Login()
    {
        // Depois de autenticar, voltar ao formulário deve abrir a agenda, em vez
        // de sugerir que o login falhou. A raiz agora pertence à Home.
        // O middleware já conferiu o cookie e o estado atual da conta antes daqui.
        return User.Identity?.IsAuthenticated == true
            ? RedirectToAction("Index", "Home")
            : View();
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Registro() => View();

    [AllowAnonymous, HttpGet]
    public IActionResult EsqueceuSenha() => View();

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Autenticar(string usuario, string senha, CancellationToken ct)
    {
        try
        {
            var user = await authService.AutenticarAsync(usuario, senha, ct);
            if (user is null)
            {
                ViewBag.Erro = "E-mail ou senha incorretos.";
                return View("Login");
            }

            // O identificador e o papel são obtidos da conta autenticada. O marcador
            // acompanha a credencial atual para que uma recuperação invalide cookies
            // antigos na validação de sessão, sem colocar o hash da senha no navegador.
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.UsuarioId.ToString()),
                new Claim(ClaimTypes.Name, user.Nome),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.TipoUsuario),
                new Claim("UsuarioId", user.UsuarioId.ToString()),
                new Claim(CredencialVersao.ClaimType, CredencialVersao.Gerar(user))
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
                new AuthenticationProperties { IsPersistent = false });
            return RedirectToAction("Index", "Home");
        }
        catch (Exception)
        {
            AppLogger.Error("Falha ao iniciar a sessão web.");
            ViewBag.Erro = "Não foi possível realizar login. Tente novamente.";
            return View("Login");
        }
        finally
        {
            AppLogger.Debug("Autenticação web finalizada.");
        }
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Registrar([FromBody] JsonElement body, CancellationToken ct)
    {
        try
        {
            await authService.RegistrarAsync(LerTexto(body, "nome"), LerTexto(body, "email"),
                LerTexto(body, "telefone"), LerTexto(body, "senha"), ct);
            return Json(new { ok = true });
        }
        catch (RegraNegocioException ex)
        {
            AppLogger.Warning("Cadastro web rejeitado pela validação.");
            return StatusCode(ex.StatusCode, new { ok = false, erro = ex.Message });
        }
        catch (Exception)
        {
            AppLogger.Error("Falha no cadastro web.");
            return StatusCode(500, new { ok = false, erro = "Não foi possível concluir o cadastro. Tente novamente." });
        }
        finally
        {
            AppLogger.Debug("Cadastro web finalizado.");
        }
    }

    // Mantemos a rota que o frontend antigo já chama, mas ela agora solicita um
    // código enviado pelo servidor. Sua resposta não confirma a existência da conta.
    [AllowAnonymous, HttpPost]
    public Task<IActionResult> VerificarEmail([FromBody] JsonElement body, CancellationToken ct) =>
        SolicitarRedefinicao(body, ct);

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> SolicitarRedefinicao([FromBody] JsonElement body, CancellationToken ct)
    {
        try
        {
            await authService.SolicitarRedefinicaoAsync(LerTexto(body, "email"), ct);
            return Json(new { ok = true, mensagem = MensagemRecuperacao });
        }
        catch (Exception)
        {
            AppLogger.Error("Falha ao solicitar recuperação pela web.");
            return StatusCode(500, new { ok = false, erro = "Não foi possível solicitar a recuperação. Tente novamente." });
        }
        finally
        {
            AppLogger.Debug("Solicitação de recuperação web finalizada.");
        }
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> RedefinirSenha([FromBody] JsonElement body, CancellationToken ct)
    {
        try
        {
            // Um código gerado ou validado apenas no navegador não comprova posse
            // do e-mail. O serviço exige o código que ele próprio enviou e persistiu.
            await authService.RedefinirSenhaAsync(LerTexto(body, "email"), LerTexto(body, "codigo"),
                LerTexto(body, "novaSenha"), ct);
            return Json(new { ok = true });
        }
        catch (RegraNegocioException ex)
        {
            AppLogger.Warning("Redefinição web rejeitada pela validação.");
            return StatusCode(ex.StatusCode, new { ok = false, erro = ex.Message });
        }
        catch (Exception)
        {
            AppLogger.Error("Falha na redefinição web.");
            return StatusCode(500, new { ok = false, erro = "Não foi possível redefinir a senha. Tente novamente." });
        }
        finally
        {
            AppLogger.Debug("Redefinição web finalizada.");
        }
    }

    [HttpGet]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public async Task<IActionResult> UsuarioLogado(CancellationToken ct)
    {
        try
        {
            if (!int.TryParse(User.FindFirstValue("UsuarioId"), out var usuarioId))
                return Unauthorized();
            var usuario = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.UsuarioId == usuarioId && u.Ativo, ct);
            if (usuario is null)
                return Unauthorized();
            return Json(new { nome = usuario.Nome, telefone = usuario.Telefone });
        }
        catch (Exception)
        {
            AppLogger.Error("Falha ao consultar o usuário da sessão web.");
            return StatusCode(500, new { erro = "Não foi possível consultar o usuário." });
        }
        finally
        {
            AppLogger.Debug("Consulta do usuário da sessão finalizada.");
        }
    }

    // Campos ausentes ou de outro tipo seguem para a validação como texto vazio.
    // Isso evita lançar exceções de JSON e devolver detalhes internos ao cliente.
    private static string LerTexto(JsonElement body, string propriedade) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty(propriedade, out var valor) && valor.ValueKind == JsonValueKind.String
            ? valor.GetString() ?? string.Empty
            : string.Empty;
}
