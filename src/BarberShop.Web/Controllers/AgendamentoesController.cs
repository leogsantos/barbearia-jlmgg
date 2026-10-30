using BarberShop.Contracts;
using BarberShop.Data;
using BarberShop.Models;
using BarberShop.Services;
using BarberShop.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Controllers;

[Authorize]
// Este controller adapta os formulários e o JSON já utilizados pela Web. As decisões
// de negócio são delegadas ao mesmo serviço consumido pela API; manter as rotas antigas
// evita obrigar a interface existente a conhecer a organização interna dos projetos.
public class AgendamentoesController(AppDbContext context, IAgendamentoService agendamentos) : Controller
{
    [HttpGet]
    public Task<IActionResult> MeusAgendamentos(CancellationToken ct)
        => ExecutarJsonAsync(async () =>
        {
            var lista = await agendamentos.ListarMeusAsync(UsuarioAtualId(), ct);
            // O JavaScript antigo apresenta todos os cartões com o rótulo "Confirmado".
            // Por isso esta projeção mostra somente reservas nesse estado: devolvendo
            // concluídos ou cancelados, a tela os apresentaria como se ainda estivessem
            // ativos. O histórico permanece completo no Core, na API e na gestão Admin.
            // Os aliases em inglês pertencem ao formato legado esperado pelo booking.js.
            return Json(lista.Where(a => string.Equals(a.Status, "Confirmado", StringComparison.OrdinalIgnoreCase))
                .Select(a => new
                {
                    id = a.AgendamentoId,
                    service = a.Servico,
                    barber = a.Barbeiro,
                    date = a.DataHora.ToString("dd/MM/yyyy"),
                    time = a.DataHora.ToString("HH:mm"),
                    price = a.ValorTotal,
                    name = a.NomeCliente,
                    phone = a.TelefoneCliente
                }));
        }, "consulta dos próprios agendamentos");

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Index(CancellationToken ct)
        => View(await context.Agendamentos.AsNoTracking().Include(a => a.Barbeiro)
            .Include(a => a.Servico).Include(a => a.Usuario).ToListAsync(ct));

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Details(int? id, CancellationToken ct)
    {
        var agendamento = await CarregarParaViewAsync(id, ct);
        return agendamento is null ? NotFound() : View(agendamento);
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await PreencherListasAsync(null, ct);
        return View();
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("UsuarioId,BarbeiroId,ServicoId,DataHora,NomeCliente,TelefoneCliente,Observacoes")] Agendamento agendamento,
        CancellationToken ct)
    {
        // Somente esta ação administrativa pode escolher o usuário de destino. O binding
        // exclui preço, estado e data de cadastro; mesmo um campo extra enviado manualmente
        // não participa do comando encaminhado ao Core.
        if (ModelState.IsValid)
        {
            try
            {
                await agendamentos.CriarAsync(agendamento.UsuarioId, MapearRequest(agendamento), ct);
                return RedirectToAction(nameof(Index));
            }
            catch (RegraNegocioException ex)
            {
                AppLogger.Warning($"Criação administrativa rejeitada. {ex.Message}");
                ModelState.AddModelError(string.Empty, ex.Message);
                Response.StatusCode = ex.StatusCode;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppLogger.Error("Falha na criação administrativa de agendamento.", ex);
                ModelState.AddModelError(string.Empty, "Não foi possível salvar o agendamento. Tente novamente.");
                Response.StatusCode = StatusCodes.Status500InternalServerError;
            }
            finally
            {
                AppLogger.Debug("Criação administrativa de agendamento finalizada.");
            }
        }

        await PreencherListasAsync(agendamento, ct);
        return View(agendamento);
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int? id, CancellationToken ct)
    {
        var agendamento = await CarregarParaViewAsync(id, ct);
        if (agendamento is null)
            return NotFound();

        await PreencherListasAsync(agendamento, ct);
        return View(agendamento);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id,
        [Bind("AgendamentoId,BarbeiroId,ServicoId,DataHora,NomeCliente,TelefoneCliente,Observacoes")] Agendamento agendamento,
        CancellationToken ct)
    {
        if (id != agendamento.AgendamentoId)
            return NotFound();

        // O usuário da sessão continua sendo o autor da operação. O serviço recebe a
        // permissão administrativa já verificada pelo atributo Authorize e mantém o
        // proprietário original, mesmo que o formulário envie outro UsuarioId.
        if (ModelState.IsValid)
        {
            try
            {
                await agendamentos.AtualizarAsync(id, UsuarioAtualId(), MapearRequest(agendamento), administrador: true, ct: ct);
                return RedirectToAction(nameof(Index));
            }
            catch (RegraNegocioException ex)
            {
                AppLogger.Warning($"Alteração administrativa rejeitada. {ex.Message}");
                ModelState.AddModelError(string.Empty, ex.Message);
                Response.StatusCode = ex.StatusCode;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppLogger.Error("Falha na alteração administrativa de agendamento.", ex);
                ModelState.AddModelError(string.Empty, "Não foi possível salvar o agendamento. Tente novamente.");
                Response.StatusCode = StatusCodes.Status500InternalServerError;
            }
            finally
            {
                AppLogger.Debug("Alteração administrativa de agendamento finalizada.");
            }
        }

        var existente = await CarregarParaViewAsync(id, ct);
        if (existente is null)
            return NotFound();

        // Ao reapresentar um formulário rejeitado, recuperamos os metadados canônicos.
        // Esses campos ajudam a exibir a reserva e não devem assumir os valores omitidos
        // pelo binding ou os valores que o navegador tentou injetar.
        agendamento.UsuarioId = existente.UsuarioId;
        agendamento.Status = existente.Status;
        agendamento.ValorTotal = existente.ValorTotal;
        agendamento.DataCriacao = existente.DataCriacao;
        await PreencherListasAsync(agendamento, ct);
        return View(agendamento);
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id, CancellationToken ct)
    {
        var agendamento = await CarregarParaViewAsync(id, ct);
        return agendamento is null ? NotFound() : View(agendamento);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        // O nome público Delete é o destino do formulário Razor. Internamente, a operação
        // cancela a reserva pelo serviço compartilhado, em vez de apagar a linha do banco.
        try
        {
            await agendamentos.CancelarAsync(id, UsuarioAtualId(), administrador: true, ct: ct);
            return RedirectToAction(nameof(Index));
        }
        catch (RegraNegocioException ex)
        {
            AppLogger.Warning($"Cancelamento administrativo rejeitado. {ex.Message}");
            ModelState.AddModelError(string.Empty, ex.Message);
            Response.StatusCode = ex.StatusCode;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error("Falha no cancelamento administrativo de agendamento.", ex);
            ModelState.AddModelError(string.Empty, "Não foi possível cancelar o agendamento. Tente novamente.");
            Response.StatusCode = StatusCodes.Status500InternalServerError;
        }
        finally
        {
            AppLogger.Debug("Cancelamento administrativo de agendamento finalizado.");
        }

        var agendamento = await CarregarParaViewAsync(id, ct);
        return agendamento is null ? NotFound() : View("Delete", agendamento);
    }

    [HttpPost]
    public Task<IActionResult> DeleteApi(int id, CancellationToken ct)
        => ExecutarJsonAsync(async () =>
        {
            // O ID no endereço apenas localiza a reserva. A propriedade é verificada no
            // Core com o usuário da sessão; não basta conhecer o ID para cancelar alguém.
            await agendamentos.CancelarAsync(id, UsuarioAtualId(), ct: ct);
            return Json(new { ok = true });
        }, "cancelamento de agendamento");

    [HttpPost]
    public Task<IActionResult> CriarAgendamento([FromBody] Agendamento? agendamento, CancellationToken ct)
        => ExecutarJsonAsync(async () =>
        {
            if (agendamento is null)
                return BadRequest(new { ok = false, erro = "Informe os dados do agendamento." });

            await agendamentos.CriarAsync(UsuarioAtualId(), MapearRequest(agendamento), ct);
            return Json(new { ok = true });
        }, "criação de agendamento");

    [HttpPost]
    public Task<IActionResult> AtualizarAgendamento([FromBody] Agendamento? agendamento, CancellationToken ct)
        => ExecutarJsonAsync(async () =>
        {
            if (agendamento is null)
                return BadRequest(new { ok = false, erro = "Informe os dados do agendamento." });

            await agendamentos.AtualizarAsync(agendamento.AgendamentoId, UsuarioAtualId(), MapearRequest(agendamento), ct: ct);
            return Json(new { ok = true });
        }, "alteração de agendamento");

    [HttpGet]
    public Task<IActionResult> ListarBarbeiros(CancellationToken ct)
        => ExecutarJsonAsync(async () => Json(await context.Barbeiros.AsNoTracking()
            .Where(b => b.Ativo)
            .Select(b => new { id = b.BarbeiroId, nome = b.Nome, iniciais = b.Iniciais })
            .ToListAsync(ct)), "listagem de barbeiros");

    [HttpGet]
    public Task<IActionResult> ListarServicos(CancellationToken ct)
        => ExecutarJsonAsync(async () => Json(await context.Servicos.AsNoTracking()
            .Where(s => s.Ativo && s.Categoria != null && s.Categoria.Ativo)
            .Select(s => new { id = s.ServicoId, nome = s.Nome, preco = s.Preco })
            .ToListAsync(ct)), "listagem de serviços");

    private int UsuarioAtualId()
        => int.TryParse(User.FindFirst("UsuarioId")?.Value, out var usuarioId) ? usuarioId : 0;

    // A Web antiga ainda envia o formato da entidade. Convertemos explicitamente apenas
    // os campos permitidos para o DTO; nunca anexamos esse objeto recebido ao DbContext.
    // Isso conserva a compatibilidade sem permitir alterar usuário, preço, status ou
    // data de criação, inclusive quando o JSON contém esses campos adicionais.
    private static AgendamentoRequest MapearRequest(Agendamento agendamento) => new()
    {
        ServicoId = agendamento.ServicoId,
        BarbeiroId = agendamento.BarbeiroId,
        DataHora = agendamento.DataHora,
        NomeCliente = agendamento.NomeCliente,
        TelefoneCliente = agendamento.TelefoneCliente,
        Observacoes = agendamento.Observacoes
    };

    private Task<Agendamento?> CarregarParaViewAsync(int? id, CancellationToken ct)
        => context.Agendamentos.AsNoTracking().Include(a => a.Barbeiro).Include(a => a.Servico)
            .Include(a => a.Usuario).SingleOrDefaultAsync(a => a.AgendamentoId == id, ct);

    private async Task PreencherListasAsync(Agendamento? agendamento, CancellationToken ct)
    {
        ViewData["BarbeiroId"] = new SelectList(await context.Barbeiros.AsNoTracking().ToListAsync(ct),
            "BarbeiroId", "Iniciais", agendamento?.BarbeiroId);
        ViewData["ServicoId"] = new SelectList(await context.Servicos.AsNoTracking().ToListAsync(ct),
            "ServicoId", "Nome", agendamento?.ServicoId);
        ViewData["UsuarioId"] = new SelectList(await context.Usuarios.AsNoTracking().ToListAsync(ct),
            "UsuarioId", "Email", agendamento?.UsuarioId);
    }

    // O adaptador mantém { ok, erro }, já reconhecido pelo JavaScript da Web, junto do
    // status HTTP de negócio. Falhas inesperadas vão para o log e recebem uma mensagem
    // pública genérica; detalhes de conexão ou exceções não são devolvidos ao navegador.
    private async Task<IActionResult> ExecutarJsonAsync(Func<Task<IActionResult>> acao, string operacao)
    {
        try
        {
            return await acao();
        }
        catch (RegraNegocioException ex)
        {
            AppLogger.Warning($"Operação web rejeitada: {operacao}. {ex.Message}");
            return StatusCode(ex.StatusCode, new { ok = false, erro = ex.Message });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLogger.Error($"Falha na operação web: {operacao}.", ex);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { ok = false, erro = "Não foi possível concluir a operação. Tente novamente." });
        }
        finally
        {
            AppLogger.Debug($"Operação web finalizada: {operacao}.");
        }
    }
}
