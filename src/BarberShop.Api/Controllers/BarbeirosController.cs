using BarberShop.Api.Dtos;
using BarberShop.Data;
using BarberShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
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

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<BarbeiroDto>> Criar([FromBody] BarbeiroRequestDto request)
    {
        var barbeiro = new Barbeiro
        {
            Nome = request.Nome.Trim(),
            Iniciais = request.Iniciais.Trim().ToUpperInvariant(),
            Telefone = request.Telefone?.Trim(),
            Email = request.Email?.Trim()
        };

        context.Barbeiros.Add(barbeiro);
        await context.SaveChangesAsync();

        return CreatedAtAction(nameof(Listar), new { id = barbeiro.BarbeiroId },
            new BarbeiroDto(barbeiro.BarbeiroId, barbeiro.Nome, barbeiro.Iniciais));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<BarbeiroDto>> Atualizar(int id, [FromBody] BarbeiroRequestDto request)
    {
        var barbeiro = await context.Barbeiros.FindAsync(id);
        if (barbeiro == null || !barbeiro.Ativo)
        {
            return NotFound(new { erro = "Barbeiro não encontrado." });
        }

        barbeiro.Nome = request.Nome.Trim();
        barbeiro.Iniciais = request.Iniciais.Trim().ToUpperInvariant();
        barbeiro.Telefone = request.Telefone?.Trim();
        barbeiro.Email = request.Email?.Trim();

        await context.SaveChangesAsync();
        return new BarbeiroDto(barbeiro.BarbeiroId, barbeiro.Nome, barbeiro.Iniciais);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Deletar(int id)
    {
        var barbeiro = await context.Barbeiros.FindAsync(id);
        if (barbeiro == null || !barbeiro.Ativo)
        {
            return NotFound(new { erro = "Barbeiro não encontrado." });
        }

        barbeiro.Ativo = false;
        await context.SaveChangesAsync();
        return NoContent();
    }
}
