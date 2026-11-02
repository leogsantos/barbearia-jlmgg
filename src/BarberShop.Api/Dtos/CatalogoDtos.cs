using System.ComponentModel.DataAnnotations;

namespace BarberShop.Api.Dtos;

public record CategoriaDto(int Id, string Nome, string? Icone);

public record ServicoDto(int Id, string Nome, int CategoriaId, string Categoria, decimal? Preco, int DuracaoMinutos);

public record BarbeiroDto(int Id, string Nome, string Iniciais);

public record CategoriaRequestDto(
    [Required, MaxLength(50)] string Nome,
    [MaxLength(50)] string? Icone);

public record ServicoRequestDto(
    [Required, MaxLength(100)] string Nome,
    int CategoriaId,
    decimal? Preco,
    [Range(1, 1440)] int DuracaoMinutos = 30);

public record BarbeiroRequestDto(
    [Required, MaxLength(100)] string Nome,
    [Required, MaxLength(5)] string Iniciais,
    [MaxLength(20)] string? Telefone,
    [EmailAddress, MaxLength(150)] string? Email);
