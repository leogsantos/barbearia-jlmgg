using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

public sealed class PasswordRecoveryWebTests
{
    [Fact]
    public async Task Page_connects_code_input_to_server_confirmation_without_promising_account_existence()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        using var page = await browser.GetAsync("/Account/EsqueceuSenha", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("id=\"forgot-code\"", html);
        Assert.Contains("autocomplete=\"one-time-code\"", html);
        Assert.Contains("CONTINUAR", html);
        Assert.Contains("servidor confirmar", html);
        Assert.Contains("id=\"forgot-password-erro\"", html);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(html,
            "<button[^>]*data-recovery-action[^>]*onclick=\"alterarEmail\\(\\)\"[^>]*>Alterar e-mail</button>").Count);
        Assert.DoesNotContain("E-mail não encontrado", html);
        Assert.DoesNotContain("Código enviado!", html);
    }

    [Fact]
    public async Task Requests_keep_same_public_response_when_account_is_missing_inactive_or_rate_limited()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        using var first = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email = TestData.ClientEmail }, ct);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var generic = await first.Content.ReadAsStringAsync(ct);
        Assert.Single(factory.Emails.Messages);
        foreach (var email in new[] { "ausente@tests.example", TestData.ClientEmail })
        {
            using var response = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email }, ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(generic, await response.Content.ReadAsStringAsync(ct));
        }
        await factory.WithDatabaseAsync(async db =>
        {
            var user = await db.Usuarios.SingleAsync(u => u.UsuarioId == TestData.OtherClientId, ct);
            user.Ativo = false;
            return await db.SaveChangesAsync(ct);
        });
        using var inactive = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email = TestData.OtherClientEmail }, ct);
        Assert.Equal(generic, await inactive.Content.ReadAsStringAsync(ct));
        Assert.Single(factory.Emails.Messages);

        // O relógio controlado verifica o intervalo e o limite por hora sem sleeps.
        for (var request = 1; request < 5; request++)
        {
            factory.Clock.Advance(TimeSpan.FromSeconds(61));
            using var response = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email = TestData.ClientEmail }, ct);
            Assert.Equal(generic, await response.Content.ReadAsStringAsync(ct));
        }
        Assert.Equal(5, factory.Emails.Messages.Count);
        factory.Clock.Advance(TimeSpan.FromSeconds(61));
        using var limited = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email = TestData.ClientEmail }, ct);
        Assert.Equal(generic, await limited.Content.ReadAsStringAsync(ct));
        Assert.Equal(5, factory.Emails.Messages.Count);
        factory.Clock.Advance(TimeSpan.FromHours(1));
        using var allowed = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email = TestData.ClientEmail }, ct);
        Assert.Equal(generic, await allowed.Content.ReadAsStringAsync(ct));
        Assert.Equal(6, factory.Emails.Messages.Count);
    }

    [Fact]
    public async Task Correct_code_is_already_expired_at_the_exact_fifteen_minute_boundary()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        var original = await factory.WithDatabaseAsync(db => db.Usuarios.Where(u => u.UsuarioId == TestData.ClientId).Select(u => u.Senha).SingleAsync(ct));
        using var request = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email = TestData.ClientEmail }, ct);
        Assert.Equal(HttpStatusCode.OK, request.StatusCode);
        var code = factory.Emails.LastCodeFor(TestData.ClientEmail);
        factory.Clock.Advance(TimeSpan.FromMinutes(15));
        using var reset = await browser.PostAsJsonAsync("/Account/RedefinirSenha", new
        {
            email = TestData.ClientEmail, codigo = code, novaSenha = "SenhaDepoisDoPrazo123!"
        }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        var body = await reset.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
        Assert.False(body.GetProperty("ok").GetBoolean());
        Assert.Equal(original, await factory.WithDatabaseAsync(db => db.Usuarios.Where(u => u.UsuarioId == TestData.ClientId).Select(u => u.Senha).SingleAsync(ct)));
    }
}
