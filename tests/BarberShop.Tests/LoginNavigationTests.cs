using System.Net;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

public sealed class LoginNavigationTests
{
    [Theory]
    [InlineData("/", true)]
    [InlineData("/Account/Login", false)]
    public async Task Anonymous_reaches_login_without_accessing_home(string path, bool redirected)
    {
        await using var factory = new WebFactory();
        using var browser = factory.CreateBrowser();
        using var response = await browser.GetAsync(path, TestContext.Current.CancellationToken);
        await AssertLoginAsync(browser, response, redirected);
    }

    [Theory]
    [InlineData("/", false)]
    [InlineData("/Account/Login", true)]
    public async Task Logged_in_customer_reaches_home_from_root_or_login(string path, bool redirected)
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        await LoginAsync(browser);
        using var response = await browser.GetAsync(path, TestContext.Current.CancellationToken);
        if (redirected)
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/", response.Headers.Location?.OriginalString);
            using var home = await browser.GetAsync(response.Headers.Location, TestContext.Current.CancellationToken);
            await AssertHomeAsync(home);
        }
        else await AssertHomeAsync(response);
    }

    [Theory]
    [InlineData("/", true)]
    [InlineData("/Account/Login", false)]
    public async Task Deactivated_account_returns_to_login_instead_of_redirecting_with_stale_cookie(string path, bool redirected)
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        await LoginAsync(browser);
        await factory.WithDatabaseAsync(async db =>
        {
            var user = await db.Usuarios.SingleAsync(u => u.UsuarioId == TestData.ClientId, TestContext.Current.CancellationToken);
            user.Ativo = false;
            return await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        using var response = await browser.GetAsync(path, TestContext.Current.CancellationToken);
        await AssertLoginAsync(browser, response, redirected);
    }

    private static async Task LoginAsync(HttpClient browser)
    {
        using var login = await browser.PostAsync("/Account/Autenticar", new FormUrlEncodedContent(new Dictionary<string,string>
        {
            ["usuario"] = TestData.ClientEmail,
            ["senha"] = TestData.Password
        }), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        // Seguir o endereço produzido pelo MVC reproduz o fluxo do navegador.
        // Os testes antigos acessavam Home/Index por fora e não percebiam a colisão.
        Assert.Equal("/", login.Headers.Location?.OriginalString);
        using var destination = await browser.GetAsync(login.Headers.Location, TestContext.Current.CancellationToken);
        await AssertHomeAsync(destination);
    }

    private static async Task AssertHomeAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains(TestData.ClientEmail, html);
        Assert.DoesNotContain("ACESSO AO SISTEMA", html);
    }

    private static async Task AssertLoginAsync(HttpClient browser, HttpResponseMessage response, bool redirected)
    {
        if (redirected)
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString ?? "");
            using var login = await browser.GetAsync(response.Headers.Location, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            Assert.Contains("ACESSO AO SISTEMA", await login.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("ACESSO AO SISTEMA", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }
    }
}
