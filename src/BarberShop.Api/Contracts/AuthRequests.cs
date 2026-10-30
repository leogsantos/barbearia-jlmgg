using System.ComponentModel.DataAnnotations;

namespace BarberShop.Api.Contracts;

// Cada pedido declara só os campos necessários para aquela operação. As anotações
// tratam formato e tamanho; as regras que consultam o banco ficam no AuthService.
// O Program também rejeita propriedades JSON que não existem nestas classes.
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

// Resposta separada da entidade para que senha e dados de recuperação não sejam
// incluídos por acidente quando a entidade ganhar novos campos no futuro.
public sealed record UsuarioResponse(int UsuarioId, string Nome, string Email, string TipoUsuario);
