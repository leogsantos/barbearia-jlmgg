using System.ComponentModel.DataAnnotations;

namespace BarberShop.Contracts;

public sealed class CriarServicoRequest
{
    [Range(1, int.MaxValue)]
    public int CategoriaServicoId { get; init; }
    [Required, MaxLength(100)]
    public string Nome { get; init; } = "";
    // Os limites usam ponto decimal escrito no código. Fixar a cultura evita que
    // um servidor em pt-BR tente lê-los com vírgula e lance erro antes da validação.
    [Range(typeof(decimal), "0", "99999999.99",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Preco { get; init; }
    [Range(1, 1440)]
    public int DuracaoMinutos { get; init; }
}

public sealed class CriarBarbeiroRequest
{
    [Required, MaxLength(100)]
    public string Nome { get; init; } = "";
    [Required, MaxLength(5)]
    public string Iniciais { get; init; } = "";
    [MaxLength(20)]
    public string? Telefone { get; init; }
    [EmailAddress, MaxLength(150)]
    public string? Email { get; init; }
}

public sealed record ServicoAdministracaoResponse(int ServicoId, int CategoriaServicoId, string Nome, decimal? Preco, int DuracaoMinutos);
public sealed record BarbeiroAdministracaoResponse(int BarbeiroId, string Nome, string Iniciais, string? Telefone, string? Email);
