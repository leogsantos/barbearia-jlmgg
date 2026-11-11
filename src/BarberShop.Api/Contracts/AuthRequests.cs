using System.ComponentModel.DataAnnotations;

namespace BarberShop.Api.Contracts;

public sealed class LoginRequest
{
    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; init; } = "";
    [Required, MaxLength(128)]
    public string Senha { get; init; } = "";
}

public sealed class CadastroRequest
{
    [Required, MaxLength(100)]
    public string Nome { get; init; } = "";
    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; init; } = "";
    [Required, MaxLength(20)]
    public string Telefone { get; init; } = "";
    [Required, MinLength(8), MaxLength(128)]
    public string Senha { get; init; } = "";
}

public sealed class EsqueciSenhaRequest
{
    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; init; } = "";
}

public sealed class RedefinirSenhaRequest
{
    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; init; } = "";
    [Required, RegularExpression(@"^\d{6}$")]
    public string Codigo { get; init; } = "";
    [Required, MinLength(8), MaxLength(128)]
    public string NovaSenha { get; init; } = "";
}

// Evita expor credenciais ao serializar a resposta.
public sealed record UsuarioResponse(int UsuarioId, string Nome, string Email, string TipoUsuario, string Telefone);
public sealed record LoginResponse(string Token, DateTimeOffset ExpiraEm, UsuarioResponse Usuario);
public sealed record MensagemResponse(string Mensagem);
public sealed record ErroResponse(string Erro);
