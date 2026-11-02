using BarberShop.Api.Dtos;
using BarberShop.Data;
using BarberShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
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

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<CategoriaDto>> Criar([FromBody] CategoriaRequestDto request)
    {
        var categoria = new CategoriaServico
        {
            Nome = request.Nome.Trim(),
            Icone = request.Icone?.Trim()
        };

        context.CategoriaServicos.Add(categoria);
        await context.SaveChangesAsync();

        return CreatedAtAction(nameof(Listar), new { id = categoria.CategoriaServicoId },
            new CategoriaDto(categoria.CategoriaServicoId, categoria.Nome, categoria.Icone));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<CategoriaDto>> Atualizar(int id, [FromBody] CategoriaRequestDto request)
    {
        var categoria = await context.CategoriaServicos.FindAsync(id);
        if (categoria == null || !categoria.Ativo)
        {
            return NotFound(new { erro = "Categoria não encontrada." });
        }

        categoria.Nome = request.Nome.Trim();
        categoria.Icone = request.Icone?.Trim();
        await context.SaveChangesAsync();

        return new CategoriaDto(categoria.CategoriaServicoId, categoria.Nome, categoria.Icone);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Deletar(int id)
    {
        var categoria = await context.CategoriaServicos.FindAsync(id);
        if (categoria == null || !categoria.Ativo)
        {
            return NotFound(new { erro = "Categoria não encontrada." });
        }

        categoria.Ativo = false;
        await context.SaveChangesAsync();
        return NoContent();
    }
}
