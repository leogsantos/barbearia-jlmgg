using System.Net;
using System.Text.RegularExpressions;
using BarberShop.Contracts;
using BarberShop.Models;
using BarberShop.Services;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

public sealed class ControllerServiceTests
{
    [Fact]
    public async Task Excluir_usuario_sem_agendamentos_desativa_sem_exigir_permissao_delete()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();

        await factory.WithDatabaseAsync(async db =>
        {
            await new AdministracaoService(db, factory.Clock).ExcluirUsuarioAsync(TestData.ClientId);
            var usuario = await db.Usuarios.AsNoTracking().SingleAsync(u => u.UsuarioId == TestData.ClientId);
            Assert.False(usuario.Ativo);
            return true;
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Edicao_direta_no_core_invalida_recuperacao_sem_trocar_credencial_ou_perfil(bool desativar)
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        await factory.WithDatabaseAsync(async db =>
        {
            var original = await db.Usuarios.AsNoTracking().SingleAsync(u => u.UsuarioId == TestData.ClientId);
            db.PasswordResetCodes.Add(CodigoPendente(factory));
            await db.SaveChangesAsync();
            var email = desativar ? original.Email : "ALTERADO@TESTS.EXAMPLE";

            await new AdministracaoService(db, factory.Clock).AtualizarUsuarioAsync(original.UsuarioId, new AtualizarUsuarioRequest
            {
                Nome = "  Nome atualizado  ", Email = email, Telefone = " 11988888888 ", Ativo = !desativar
            });

            var salvo = await db.Usuarios.AsNoTracking().SingleAsync(u => u.UsuarioId == original.UsuarioId);
            Assert.Equal("Nome atualizado", salvo.Nome);
            Assert.Equal(email.ToLowerInvariant(), salvo.Email);
            Assert.Equal("11988888888", salvo.Telefone);
            Assert.Equal(!desativar, salvo.Ativo);
            Assert.Equal(original.Senha, salvo.Senha);
            Assert.Equal(original.TipoUsuario, salvo.TipoUsuario);
            Assert.Equal(original.DataCadastro, salvo.DataCadastro);
            Assert.NotNull(await db.PasswordResetCodes.Select(c => c.UtilizadoEmUtc).SingleAsync());
            return true;
        });
    }

    [Fact]
    public async Task Edicao_direta_no_core_rejeita_email_duplicado_e_preserva_recuperacao()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        await factory.WithDatabaseAsync(async db =>
        {
            db.PasswordResetCodes.Add(CodigoPendente(factory));
            await db.SaveChangesAsync();

            var erro = await Assert.ThrowsAsync<RegraNegocioException>(() =>
                new AdministracaoService(db, factory.Clock).AtualizarUsuarioAsync(TestData.ClientId, new AtualizarUsuarioRequest
                {
                    Nome = "Outro nome", Email = TestData.OtherClientEmail.ToUpperInvariant(),
                    Telefone = "11988888888", Ativo = true
                }));

            Assert.Equal(409, erro.StatusCode);
            Assert.Equal(TestData.ClientEmail, await db.Usuarios.Where(u => u.UsuarioId == TestData.ClientId).Select(u => u.Email).SingleAsync());
            Assert.Null(await db.PasswordResetCodes.Select(c => c.UtilizadoEmUtc).SingleAsync());
            return true;
        });
    }

    [Fact]
    public async Task Edicao_administrativa_exibe_apenas_os_campos_editaveis_sem_exigir_senha()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var administrador = factory.CreateBrowser();
        await LoginAsync(administrador, TestData.AdminEmail);

        using var resposta = await administrador.GetAsync($"/Usuarios/Edit/{TestData.ClientId}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var html = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var campos = Regex.Matches(html, "<input\\b[^>]*\\bname=\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            .Select(campo => campo.Groups[1].Value).ToArray();
        foreach (var nome in new[] { "UsuarioId", "Nome", "Email", "Telefone", "Ativo", "__RequestVerificationToken" })
            Assert.Contains(nome, campos);
        foreach (var nome in new[] { "Senha", "TipoUsuario", "DataCadastro" })
            Assert.DoesNotContain(nome, campos);
    }

    private static PasswordResetCode CodigoPendente(WebFactory factory) => new()
    {
        UsuarioId = TestData.ClientId, CodigoHash = "hash-do-codigo-de-teste",
        CriadoEmUtc = factory.Clock.GetUtcNow(), ExpiraEmUtc = factory.Clock.GetUtcNow().AddMinutes(15)
    };

    private static async Task LoginAsync(HttpClient browser, string email)
    {
        using var resposta = await browser.PostAsync("/Account/Autenticar", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["usuario"] = email, ["senha"] = TestData.Password }), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
    }
}
