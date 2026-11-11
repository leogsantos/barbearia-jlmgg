using BarberShop.Contracts;
using BarberShop.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BarberShop.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin")]
// A role é conferida pelo ASP.NET antes de chamar qualquer método desta classe.
// As validações dos dados continuam no serviço para serem reaproveitadas e testadas.
public sealed class AdministracaoController(AdministracaoService administracao) : ControllerBase
{
    [HttpPost("servicos")]
    public async Task<IActionResult> CriarServico(CriarServicoRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await administracao.CriarServicoAsync(request, ct));

    [HttpPost("barbeiros")]
    public async Task<IActionResult> CriarBarbeiro(CriarBarbeiroRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await administracao.CriarBarbeiroAsync(request, ct));
}
