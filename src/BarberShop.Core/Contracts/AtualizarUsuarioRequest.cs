using System.ComponentModel.DataAnnotations;

namespace BarberShop.Contracts;

// A edição administrativa não troca senha, papel nem data de cadastro.
public sealed class AtualizarUsuarioRequest
{
    [Required, MaxLength(100)]
    public string Nome { get; init; } = "";

    [Required, EmailAddress, MaxLength(150)]
    public string Email { get; init; } = "";

    [Required, MaxLength(20)]
    public string Telefone { get; init; } = "";

    public bool Ativo { get; init; }
}
