namespace BarberShop.Api.Dtos;

public record CategoriaDto(int Id, string Nome, string? Icone);

public record ServicoDto(int Id, string Nome, int CategoriaId, string Categoria, decimal? Preco, int DuracaoMinutos);

public record BarbeiroDto(int Id, string Nome, string Iniciais);
