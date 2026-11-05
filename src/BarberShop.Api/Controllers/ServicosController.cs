using BarberShop.Api.Dtos;
using BarberShop.Data;
using BarberShop.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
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

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ServicoDto>> Criar([FromBody] ServicoRequestDto request)
    {
        var categoria = await context.CategoriaServicos
            .FirstOrDefaultAsync(c => c.CategoriaServicoId == request.CategoriaId && c.Ativo);
        if (categoria == null)
        {
            return BadRequest(new { erro = "Categoria inválida ou inativa." });
        }

        var servico = new Servico
        {
            Nome = request.Nome.Trim(),
            CategoriaServicoId = categoria.CategoriaServicoId,
            Preco = request.Preco,
            DuracaoMinutos = request.DuracaoMinutos
        };

        context.Servicos.Add(servico);
        await context.SaveChangesAsync();

        return CreatedAtAction(nameof(Listar), new { id = servico.ServicoId },
            new ServicoDto(servico.ServicoId, servico.Nome, categoria.CategoriaServicoId, categoria.Nome,
                servico.Preco, servico.DuracaoMinutos));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ServicoDto>> Atualizar(int id, [FromBody] ServicoRequestDto request)
    {
        var servico = await context.Servicos.FindAsync(id);
        if (servico == null || !servico.Ativo)
        {
            return NotFound(new { erro = "Serviço não encontrado." });
        }

        var categoria = await context.CategoriaServicos
            .FirstOrDefaultAsync(c => c.CategoriaServicoId == request.CategoriaId && c.Ativo);
        if (categoria == null)
        {
            return BadRequest(new { erro = "Categoria inválida ou inativa." });
        }

        servico.Nome = request.Nome.Trim();
        servico.CategoriaServicoId = categoria.CategoriaServicoId;
        servico.Preco = request.Preco;
        servico.DuracaoMinutos = request.DuracaoMinutos;
        await context.SaveChangesAsync();

        return new ServicoDto(servico.ServicoId, servico.Nome, categoria.CategoriaServicoId, categoria.Nome,
            servico.Preco, servico.DuracaoMinutos);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Deletar(int id)
    {
        var servico = await context.Servicos.FindAsync(id);
        if (servico == null || !servico.Ativo)
        {
            return NotFound(new { erro = "Serviço não encontrado." });
        }

        servico.Ativo = false;
        await context.SaveChangesAsync();
        return NoContent();
    }
}
