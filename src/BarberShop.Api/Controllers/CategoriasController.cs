using BarberShop.Api.Dtos;
using BarberShop.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Api.Controllers;

[ApiController]
[Route("api/categorias")]
public class CategoriasController(AppDbContext context) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CategoriaDto>>> Listar() =>
        await context.CategoriaServicos
            .AsNoTracking()
            .Where(c => c.Ativo)
            .OrderBy(c => c.Nome)
            .Select(c => new CategoriaDto(c.CategoriaServicoId, c.Nome, c.Icone))
            .ToListAsync();
}
