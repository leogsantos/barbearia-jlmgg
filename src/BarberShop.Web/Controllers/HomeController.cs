using BarberShop.Models;
using BarberShop.Services;
using BarberShop.Utils;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;

namespace BarberShop.Controllers
{
    [Authorize]
    public class HomeController(IAgendamentoService agendamentos) : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelarAgendamento(int id, CancellationToken ct)
        {
            try
            {
                var usuarioId = int.TryParse(User.FindFirst("UsuarioId")?.Value, out var atual) ? atual : 0;
                await agendamentos.CancelarAsync(id, usuarioId, ct: ct);
                return Json(new { sucesso = true });
            }
            catch (RegraNegocioException ex)
            {
                return StatusCode(ex.StatusCode, new { sucesso = false, erro = ex.Message });
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppLogger.Error("Falha no cancelamento pela Home.", ex);
                return StatusCode(500, new { sucesso = false, erro = "Não foi possível cancelar o agendamento." });
            }
            finally { AppLogger.Debug("Cancelamento pela Home finalizado."); }
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

    }
}
