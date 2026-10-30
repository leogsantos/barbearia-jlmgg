using BarberShop.Api.Authentication;
using BarberShop.Api.Contracts;
using BarberShop.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberShop.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/auth")]
// Estes endpoints precisam estar disponíveis antes do login. Isso não libera a
// agenda nem a administração: os outros controllers exigem autenticação própria.
public sealed class AuthController(IAuthService authService, JwtTokenService tokens) : ControllerBase
{
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        // Web e API conferem a senha pelo mesmo serviço. Aqui só muda a forma de
        // representar a sessão: a API devolve JWT; a Web cria um cookie.
        var usuario = await authService.AutenticarAsync(request.Email, request.Senha, ct);
        if (usuario is null)
            return Unauthorized(new { erro = "E-mail ou senha inválidos." });

        var token = tokens.Criar(usuario);
        // A projeção evita serializar a entidade Usuario, que também contém a senha
        // armazenada no banco. O consumidor recebe apenas os dados públicos do login.
        return Ok(new
        {
            token = token.Token,
            expiraEm = token.ExpiraEm,
            usuario = new UsuarioResponse(usuario.UsuarioId, usuario.Nome, usuario.Email, usuario.TipoUsuario)
        });
    }

    [HttpPost("cadastro")]
    public async Task<IActionResult> Cadastrar(CadastroRequest request, CancellationToken ct)
    {
        // O perfil inicial é definido no Core como Cliente. Não existe um campo
        // TipoUsuario neste pedido para o próprio cadastro se promover a Admin.
        var usuario = await authService.RegistrarAsync(request.Nome, request.Email, request.Telefone, request.Senha, ct);
        return StatusCode(StatusCodes.Status201Created,
            new UsuarioResponse(usuario.UsuarioId, usuario.Nome, usuario.Email, usuario.TipoUsuario));
    }

    [HttpPost("esqueci-senha")]
    public async Task<IActionResult> EsqueciSenha(EsqueciSenhaRequest request, CancellationToken ct)
    {
        // A mensagem é a mesma para e-mail existente ou ausente. O código é enviado
        // pelo canal de e-mail, nunca devolvido nesta resposta pública.
        await authService.SolicitarRedefinicaoAsync(request.Email, ct);
        return Ok(new { mensagem = "Se esse e-mail existir, enviamos um código de recuperação." });
    }

    [HttpPost("redefinir-senha")]
    public async Task<IActionResult> RedefinirSenha(RedefinirSenhaRequest request, CancellationToken ct)
    {
        // Saber o e-mail não basta. O serviço precisa conferir o código, a validade,
        // as tentativas anteriores e se ele já foi consumido antes de alterar a senha.
        await authService.RedefinirSenhaAsync(request.Email, request.Codigo, request.NovaSenha, ct);
        return Ok(new { mensagem = "Senha redefinida com sucesso." });
    }
}
