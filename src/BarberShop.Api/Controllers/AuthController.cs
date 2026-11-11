using BarberShop.Api.Authentication;
using BarberShop.Api.Contracts;
using BarberShop.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberShop.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/auth")]
[ProducesResponseType(typeof(ErroResponse), StatusCodes.Status500InternalServerError)]
// Login, cadastro e recuperação precisam estar disponíveis antes da autenticação.
public sealed class AuthController(IAuthService authService, JwtTokenService tokens) : ControllerBase
{
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        // A verificação é compartilhada com a Web; a API devolve JWT.
        var usuario = await authService.AutenticarAsync(request.Email, request.Senha, ct);
        if (usuario is null)
            return Unauthorized(new ErroResponse("E-mail ou senha inválidos."));

        var token = tokens.Criar(usuario);
        // O DTO expõe os dados públicos do usuário, sem sua credencial.
        return Ok(new LoginResponse(token.Token, token.ExpiraEm,
            new UsuarioResponse(usuario.UsuarioId, usuario.Nome, usuario.Email, usuario.TipoUsuario, usuario.Telefone)));
    }

    [HttpPost("cadastro")]
    [ProducesResponseType(typeof(UsuarioResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UsuarioResponse>> Cadastrar(CadastroRequest request, CancellationToken ct)
    {
        // O Core define o perfil Cliente; o cadastro não aceita um papel escolhido pelo usuário.
        var usuario = await authService.RegistrarAsync(request.Nome, request.Email, request.Telefone, request.Senha, ct);
        return StatusCode(StatusCodes.Status201Created,
            new UsuarioResponse(usuario.UsuarioId, usuario.Nome, usuario.Email, usuario.TipoUsuario, usuario.Telefone));
    }

    [HttpPost("esqueci-senha")]
    [ProducesResponseType(typeof(MensagemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MensagemResponse>> EsqueciSenha(EsqueciSenhaRequest request, CancellationToken ct)
    {
        // A resposta não confirma a conta nem revela o código enviado por e-mail.
        await authService.SolicitarRedefinicaoAsync(request.Email, ct);
        return Ok(new MensagemResponse("Se esse e-mail existir, enviamos um código de recuperação."));
    }

    [HttpPost("redefinir-senha")]
    [ProducesResponseType(typeof(MensagemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErroResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MensagemResponse>> RedefinirSenha(RedefinirSenhaRequest request, CancellationToken ct)
    {
        // O serviço confere validade, tentativas e consumo do código antes de alterar a senha.
        await authService.RedefinirSenhaAsync(request.Email, request.Codigo, request.NovaSenha, ct);
        return Ok(new MensagemResponse("Senha redefinida com sucesso."));
    }
}
