using BarberShop.Api.Dtos;
using BarberShop.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Api.Controllers;

[ApiController]
[Route("api/barbeiros")]
public class BarbeirosController(AppDbContext context) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<BarbeiroDto>>> Listar() =>
        await context.Barbeiros
            .AsNoTracking()
            .Where(b => b.Ativo)
            .OrderBy(b => b.Nome)
            .Select(b => new BarbeiroDto(b.BarbeiroId, b.Nome, b.Iniciais))
            .ToListAsync();
}
