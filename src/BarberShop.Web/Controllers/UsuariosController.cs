using BarberShop.Authentication;
using BarberShop.Contracts;
using BarberShop.Data;
using BarberShop.Models;
using BarberShop.Services;
using BarberShop.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Controllers;

[Authorize(Roles = "Admin")]
public class UsuariosController(AppDbContext context, IAuthService authService, AdministracaoService administracao) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try
        {
            var usuarios = await context.Usuarios.AsNoTracking().ToListAsync(ct);
            // As views antigas têm um campo Senha. Entregamos cópias sem esse valor,
            // inclusive para administradores, preservando a interface sem expor hashes.
            foreach (var usuario in usuarios)
                usuario.Senha = string.Empty;
            return View(usuarios);
        }
        catch (Exception)
        {
            AppLogger.Error("Falha ao listar usuários na administração.");
            return StatusCode(500, "Não foi possível consultar os usuários.");
        }
        finally
        {
            AppLogger.Debug("Listagem administrativa de usuários finalizada.");
        }
    }

    [HttpGet]
    public Task<IActionResult> Details(int? id, CancellationToken ct) => ExibirUsuario(id, nameof(Details), ct);

    [HttpGet]
    public IActionResult Create() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Nome,Email,Telefone,Senha")] Usuario usuario, string confirmarSenha, CancellationToken ct)
    {
        try
        {
            if (usuario.Senha != confirmarSenha)
                ModelState.AddModelError("confirmarSenha", "As senhas não coincidem.");
            if (ModelState.IsValid)
            {
                await authService.RegistrarAsync(usuario.Nome, usuario.Email, usuario.Telefone, usuario.Senha, ct);
                return RedirectToAction(nameof(Index));
            }
        }
        catch (RegraNegocioException ex)
        {
            AppLogger.Warning("Cadastro administrativo de usuário rejeitado.");
            ModelState.AddModelError(string.Empty, ex.Message);
        }
        catch (Exception)
        {
            AppLogger.Error("Falha ao cadastrar usuário na administração.");
            ModelState.AddModelError(string.Empty, "Não foi possível salvar o usuário. Tente novamente.");
        }
        finally
        {
            AppLogger.Debug("Cadastro administrativo de usuário finalizado.");
        }
        return View(LimparSenha(usuario));
    }

    [HttpGet]
    public Task<IActionResult> Edit(int? id, CancellationToken ct) => ExibirUsuario(id, nameof(Edit), ct);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("UsuarioId,Nome,Email,Telefone,Ativo")] Usuario usuario, CancellationToken ct)
    {
        try
        {
            if (id != usuario.UsuarioId)
                return NotFound();

            // O formulário legado ainda pode enviar Senha, TipoUsuario e DataCadastro.
            // O Bind os ignora, e a entidade original preserva esses valores. Removemos
            // apenas a validação de Senha, que não faz parte desta operação de edição.
            ModelState.Remove(nameof(Usuario.Senha));
            var existente = await context.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.UsuarioId == id, ct);
            if (existente is null)
                return NotFound();

            usuario.TipoUsuario = existente.TipoUsuario;
            usuario.DataCadastro = existente.DataCadastro;
            if (ModelState.IsValid)
            {
                await administracao.AtualizarUsuarioAsync(id, new AtualizarUsuarioRequest
                {
                    Nome = usuario.Nome, Email = usuario.Email,
                    Telefone = usuario.Telefone, Ativo = usuario.Ativo
                }, ct);
                return RedirectToAction(nameof(Index));
            }
        }
        catch (RegraNegocioException ex)
        {
            if (ex.StatusCode == 404)
                return NotFound();
            AppLogger.Warning("Edição administrativa de usuário rejeitada.");
            ModelState.AddModelError(string.Empty, ex.Message);
        }
        catch (Exception)
        {
            AppLogger.Error("Falha ao editar usuário na administração.");
            ModelState.AddModelError(string.Empty, "Não foi possível salvar o usuário. Tente novamente.");
        }
        finally
        {
            AppLogger.Debug("Edição administrativa de usuário finalizada.");
        }
        return View(LimparSenha(usuario));
    }

    [HttpGet]
    public Task<IActionResult> Delete(int? id, CancellationToken ct) => ExibirUsuario(id, nameof(Delete), ct);

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        try
        {
            await administracao.ExcluirUsuarioAsync(id, ct);
            return RedirectToAction(nameof(Index));
        }
        catch (RegraNegocioException ex)
        {
            if (ex.StatusCode == 404)
                return NotFound();
            AppLogger.Warning("Exclusão administrativa de usuário rejeitada.");
            return StatusCode(ex.StatusCode, ex.Message);
        }
        catch (Exception)
        {
            AppLogger.Error("Falha ao excluir usuário na administração.");
            return StatusCode(500, "Não foi possível excluir o usuário.");
        }
        finally
        {
            AppLogger.Debug("Exclusão administrativa de usuário finalizada.");
        }
    }

    private async Task<IActionResult> ExibirUsuario(int? id, string view, CancellationToken ct)
    {
        try
        {
            if (id is null)
                return NotFound();
            var usuario = await context.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.UsuarioId == id, ct);
            return usuario is null ? NotFound() : View(view, LimparSenha(usuario));
        }
        catch (Exception)
        {
            AppLogger.Error("Falha ao consultar usuário na administração.");
            return StatusCode(500, "Não foi possível consultar o usuário.");
        }
        finally
        {
            AppLogger.Debug("Consulta administrativa de usuário finalizada.");
        }
    }

    private Usuario LimparSenha(Usuario usuario)
    {
        // Limpar só a propriedade não basta: os tag helpers dão preferência ao valor
        // postado no ModelState. Removemos também esse valor para não refletir a senha
        // no HTML quando um formulário de cadastro ou edição precisar ser reapresentado.
        usuario.Senha = string.Empty;
        ModelState.Remove(nameof(Usuario.Senha));
        ModelState.Remove("confirmarSenha");
        return usuario;
    }

}
