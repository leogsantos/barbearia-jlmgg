using BarberShop.Api.Dtos;
using BarberShop.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Api.Controllers;

[ApiController]
[Route("api/servicos")]
public class ServicosController(AppDbContext context) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ServicoDto>>> Listar([FromQuery] int? categoriaId) =>
        await context.Servicos
            .AsNoTracking()
            .Where(s => s.Ativo && (categoriaId == null || s.CategoriaServicoId == categoriaId))
            .OrderBy(s => s.Categoria!.Nome).ThenBy(s => s.Nome)
            .Select(s => new ServicoDto(s.ServicoId, s.Nome, s.CategoriaServicoId, s.Categoria!.Nome, s.Preco, s.DuracaoMinutos))
            .ToListAsync();
}
