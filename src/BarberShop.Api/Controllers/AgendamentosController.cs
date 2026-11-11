using BarberShop.Contracts;
using BarberShop.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberShop.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/agendamentos")]
public sealed class AgendamentosController(IAgendamentoService agendamentos) : ControllerBase
{
    // O proprietário vem do token, nunca do JSON.
    private int UsuarioId => int.Parse(User.FindFirst("UsuarioId")!.Value);

    [HttpGet("meus")]
    public async Task<ActionResult<IReadOnlyList<AgendamentoResponse>>> Meus(CancellationToken ct)
        => Ok(await agendamentos.ListarMeusAsync(UsuarioId, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AgendamentoResponse>> Obter(int id, CancellationToken ct)
        => Ok(await agendamentos.ObterAsync(id, UsuarioId, ct: ct));

    [HttpPost]
    public async Task<ActionResult<AgendamentoResponse>> Criar(AgendamentoRequest request, CancellationToken ct)
    {
        // Preço, status e disponibilidade são definidos pelo Core.
        var criado = await agendamentos.CriarAsync(UsuarioId, request, ct);
        return CreatedAtAction(nameof(Obter), new { id = criado.AgendamentoId }, criado);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AgendamentoResponse>> Atualizar(int id, AgendamentoRequest request, CancellationToken ct)
        => Ok(await agendamentos.AtualizarAsync(id, UsuarioId, request, ct: ct));

    [HttpPost("{id:int}/cancelar")]
    public async Task<IActionResult> Cancelar(int id, CancellationToken ct)
    {
        // Preserva o histórico e aceita cancelamento repetido.
        await agendamentos.CancelarAsync(id, UsuarioId, ct: ct);
        return NoContent();
    }
}
