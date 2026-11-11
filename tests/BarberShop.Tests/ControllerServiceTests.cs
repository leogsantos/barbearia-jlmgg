using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using BarberShop.Contracts;
using BarberShop.Models;
using BarberShop.Services;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

public sealed class ControllerServiceTests
{
    [Fact]
    public async Task Home_cancelamento_persiste_no_core_e_conserva_o_historico()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        var id = await CriarReservaAsync(factory);
        using var cliente = factory.CreateBrowser();
        await LoginAsync(cliente, TestData.ClientEmail);

        using var resposta = await CancelarComTokenAsync(cliente, id);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.True((await resposta.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("sucesso").GetBoolean());
        using var repeticao = await CancelarComTokenAsync(cliente, id);
        Assert.Equal(HttpStatusCode.OK, repeticao.StatusCode);
        var salvo = await factory.WithDatabaseAsync(db => db.Agendamentos.AsNoTracking().SingleAsync());
        Assert.Equal(id, salvo.AgendamentoId);
        Assert.Equal(TestData.ClientId, salvo.UsuarioId);
        Assert.Equal("Cancelado", salvo.Status);
    }

    [Fact]
    public async Task Home_cancelamento_nao_aceita_reserva_de_outro_cliente()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        var id = await CriarReservaAsync(factory);
        using var outro = factory.CreateBrowser();
        await LoginAsync(outro, TestData.OtherClientEmail);

        using var resposta = await CancelarComTokenAsync(outro, id);

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.False((await resposta.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("sucesso").GetBoolean());
        Assert.Equal("Confirmado", await factory.WithDatabaseAsync(db => db.Agendamentos.Select(a => a.Status).SingleAsync()));
    }

    [Fact]
    public async Task Home_cancelamento_inexistente_retorna_404_em_vez_de_simular_sucesso()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var cliente = factory.CreateBrowser();
        await LoginAsync(cliente, TestData.ClientEmail);

        using var resposta = await CancelarComTokenAsync(cliente, 999999);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.False((await resposta.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("sucesso").GetBoolean());
    }

    [Fact]
    public async Task Home_cancelamento_exige_login()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        var id = await CriarReservaAsync(factory);
        using var visitante = factory.CreateBrowser();

        using var resposta = await visitante.PostAsync($"/Home/CancelarAgendamento?id={id}", null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
        Assert.Contains("/Account/Login", resposta.Headers.Location?.ToString() ?? string.Empty);
        Assert.Equal("Confirmado", await factory.WithDatabaseAsync(db => db.Agendamentos.Select(a => a.Status).SingleAsync()));
    }

    [Fact]
    public async Task Home_cancelamento_autenticado_sem_token_retorna_400_sem_gravar()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        var id = await CriarReservaAsync(factory);
        using var cliente = factory.CreateBrowser();
        await LoginAsync(cliente, TestData.ClientEmail);

        using var resposta = await cliente.PostAsync($"/Home/CancelarAgendamento?id={id}", null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("Confirmado", await factory.WithDatabaseAsync(db => db.Agendamentos.Select(a => a.Status).SingleAsync()));
    }

    [Fact]
    public async Task Home_cancelamento_autenticado_com_token_invalido_retorna_400_sem_gravar()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        var id = await CriarReservaAsync(factory);
        using var cliente = factory.CreateBrowser();
        await LoginAsync(cliente, TestData.ClientEmail);
        await LerTokenAsync(cliente);
        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = "token-invalido"
        });

        using var resposta = await cliente.PostAsync($"/Home/CancelarAgendamento?id={id}", formulario, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("Confirmado", await factory.WithDatabaseAsync(db => db.Agendamentos.Select(a => a.Status).SingleAsync()));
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

    private static Task<int> CriarReservaAsync(WebFactory factory) => factory.WithDatabaseAsync(async db =>
    {
        var reserva = new Agendamento
        {
            UsuarioId = TestData.ClientId, BarbeiroId = 1, ServicoId = 1,
            DataHora = factory.Clock.GetUtcNow().ToOffset(TimeSpan.FromHours(-3)).Date.AddDays(3).AddHours(14),
            NomeCliente = "Cliente da Home", TelefoneCliente = "11999999999", Status = "Confirmado", ValorTotal = 40m
        };
        db.Agendamentos.Add(reserva);
        await db.SaveChangesAsync();
        return reserva.AgendamentoId;
    });

    private static async Task<HttpResponseMessage> CancelarComTokenAsync(HttpClient browser, int id)
    {
        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await LerTokenAsync(browser)
        });
        return await browser.PostAsync($"/Home/CancelarAgendamento?id={id}", formulario, TestContext.Current.CancellationToken);
    }

    private static async Task<string> LerTokenAsync(HttpClient browser)
    {
        using var resposta = await browser.GetAsync("/Home/Index", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var html = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var campo = Regex.Match(html,
            "<input\\b(?=[^>]*\\bname=\"__RequestVerificationToken\")(?=[^>]*\\bvalue=\"([^\"]+)\")[^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        Assert.True(campo.Success, "A Home precisa emitir o token antifalsificação para a sessão atual.");
        return WebUtility.HtmlDecode(campo.Groups[1].Value);
    }

    private static async Task LoginAsync(HttpClient browser, string email)
    {
        using var resposta = await browser.PostAsync("/Account/Autenticar", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["usuario"] = email, ["senha"] = TestData.Password }), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
    }
}
