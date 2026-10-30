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
    // O identificador vem do token validado pelo middleware. Recebê-lo no JSON
    // permitiria tentar marcar ou alterar uma reserva em nome de outra pessoa.
    private int UsuarioId => int.Parse(User.FindFirst("UsuarioId")!.Value);

    [HttpGet("meus")]
    // O filtro por proprietário é feito no serviço, antes de os dados saírem do banco.
    public async Task<ActionResult<IReadOnlyList<AgendamentoResponse>>> Meus(CancellationToken ct)
        => Ok(await agendamentos.ListarMeusAsync(UsuarioId, ct));

    [HttpGet("{id:int}")]
    // Conhecer o ID da reserva não dá acesso a ela: ObterAsync também confere o dono.
    public async Task<ActionResult<AgendamentoResponse>> Obter(int id, CancellationToken ct)
        => Ok(await agendamentos.ObterAsync(id, UsuarioId, ct: ct));

    [HttpPost]
    public async Task<ActionResult<AgendamentoResponse>> Criar(AgendamentoRequest request, CancellationToken ct)
    {
        // O controller adapta HTTP; preço, estado e disponibilidade são decisões
        // do Core, reutilizadas pelo site. O DTO não aceita esses campos do cliente.
        var criado = await agendamentos.CriarAsync(UsuarioId, request, ct);
        // Além do 201, Location informa a URL onde o consumidor pode consultar
        // o recurso recém-criado. Não é necessário inventar essa URL no app.
        return CreatedAtAction(nameof(Obter), new { id = criado.AgendamentoId }, criado);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AgendamentoResponse>> Atualizar(int id, AgendamentoRequest request, CancellationToken ct)
        => Ok(await agendamentos.AtualizarAsync(id, UsuarioId, request, ct: ct));

    [HttpPost("{id:int}/cancelar")]
    public async Task<IActionResult> Cancelar(int id, CancellationToken ct)
    {
        // Cancelar preserva a reserva no histórico. Uma segunda chamada é aceita
        // sem criar um novo efeito; isso ajuda quando o app repete um pedido após falha de rede.
        await agendamentos.CancelarAsync(id, UsuarioId, ct: ct);
        return NoContent();
    }
}
