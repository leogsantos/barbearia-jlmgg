using BarberShop.Api.Authentication;
using BarberShop.Api.Contracts;
using BarberShop.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberShop.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/auth")]
// Login, cadastro e recuperação precisam estar disponíveis antes da autenticação.
public sealed class AuthController(IAuthService authService, JwtTokenService tokens) : ControllerBase
{
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        // A verificação é compartilhada com a Web; a API devolve JWT.
        var usuario = await authService.AutenticarAsync(request.Email, request.Senha, ct);
        if (usuario is null)
            return Unauthorized(new { erro = "E-mail ou senha inválidos." });

        var token = tokens.Criar(usuario);
        // O DTO expõe os dados públicos do usuário, sem sua credencial.
        return Ok(new
        {
            token = token.Token,
            expiraEm = token.ExpiraEm,
            usuario = new UsuarioResponse(usuario.UsuarioId, usuario.Nome, usuario.Email, usuario.TipoUsuario, usuario.Telefone)
        });
    }

    [HttpPost("cadastro")]
    public async Task<IActionResult> Cadastrar(CadastroRequest request, CancellationToken ct)
    {
        // O Core define o perfil Cliente; o cadastro não aceita um papel escolhido pelo usuário.
        var usuario = await authService.RegistrarAsync(request.Nome, request.Email, request.Telefone, request.Senha, ct);
        return StatusCode(StatusCodes.Status201Created,
            new UsuarioResponse(usuario.UsuarioId, usuario.Nome, usuario.Email, usuario.TipoUsuario, usuario.Telefone));
    }

    [HttpPost("esqueci-senha")]
    public async Task<IActionResult> EsqueciSenha(EsqueciSenhaRequest request, CancellationToken ct)
    {
        // A resposta não confirma a conta nem revela o código enviado por e-mail.
        await authService.SolicitarRedefinicaoAsync(request.Email, ct);
        return Ok(new { mensagem = "Se esse e-mail existir, enviamos um código de recuperação." });
    }

    [HttpPost("redefinir-senha")]
    public async Task<IActionResult> RedefinirSenha(RedefinirSenhaRequest request, CancellationToken ct)
    {
        // O serviço confere validade, tentativas e consumo do código antes de alterar a senha.
        await authService.RedefinirSenhaAsync(request.Email, request.Codigo, request.NovaSenha, ct);
        return Ok(new { mensagem = "Senha redefinida com sucesso." });
    }
}
