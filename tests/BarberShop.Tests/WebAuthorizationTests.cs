using System.Net;
using System.Net.Http.Json;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using BarberShop.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

public sealed class WebAuthorizationTests
{
    [Theory]
    [InlineData("/Usuarios")]
    [InlineData("/Barbeiroes")]
    [InlineData("/Servicoes")]
    [InlineData("/Agendamentoes")]
    public async Task Anonymous_cannot_open_administration(string path)
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        var response = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.ToString() ?? string.Empty);
    }

    [Theory]
    [InlineData("/Usuarios")]
    [InlineData("/Barbeiroes")]
    [InlineData("/Servicoes")]
    [InlineData("/Agendamentoes")]
    public async Task Client_cannot_open_administration(string path)
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        await LoginAsync(browser, TestData.ClientEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync(path)).StatusCode);
    }

    [Theory]
    [InlineData("/Usuarios")]
    [InlineData("/Barbeiroes")]
    [InlineData("/Servicoes")]
    [InlineData("/Agendamentoes")]
    public async Task Admin_can_open_administration_without_passwords_in_html(string path)
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        await LoginAsync(browser, TestData.AdminEmail);
        var response = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(TestData.Password, html);
        foreach (var hash in await factory.WithDatabaseAsync(db => db.Usuarios.Select(u => u.Senha).ToListAsync()))
        {
            Assert.DoesNotContain(hash, html);
            Assert.DoesNotContain(HtmlEncoder.Default.Encode(hash), html);
        }
    }

    [Fact]
    public async Task Admin_edit_preserves_password_role_and_creation_date_despite_extra_fields()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        var before = await factory.WithDatabaseAsync(db => db.Usuarios.AsNoTracking().SingleAsync(u => u.UsuarioId == TestData.ClientId));
        using var browser = factory.CreateBrowser();
        await LoginAsync(browser, TestData.AdminEmail);
        var token = await ReadAntiforgeryAsync(browser, $"/Usuarios/Edit/{TestData.ClientId}");
        var response = await browser.PostAsync($"/Usuarios/Edit/{TestData.ClientId}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["UsuarioId"] = TestData.ClientId.ToString(),
            ["Nome"] = "Nome alterado pela administração",
            ["Email"] = "editado@tests.example",
            ["Telefone"] = "11988888888",
            ["Ativo"] = "true",
            ["TipoUsuario"] = "Admin",
            ["Senha"] = "SenhaInjetada123!",
            ["DataCadastro"] = "2000-01-01"
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var after = await factory.WithDatabaseAsync(db => db.Usuarios.AsNoTracking().SingleAsync(u => u.UsuarioId == TestData.ClientId));
        Assert.Equal("Nome alterado pela administração", after.Nome);
        Assert.Equal("editado@tests.example", after.Email);
        Assert.Equal("11988888888", after.Telefone);
        Assert.Equal(before.TipoUsuario, after.TipoUsuario);
        Assert.Equal(before.Senha, after.Senha);
        Assert.Equal(before.DataCadastro, after.DataCadastro);
        Assert.Equal(PasswordVerificationResult.Success,
            new PasswordHasher<Usuario>().VerifyHashedPassword(after, after.Senha, TestData.Password));
    }

    [Fact]
    public async Task Admin_create_also_hashes_password_and_ignores_posted_role()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        await LoginAsync(browser, TestData.AdminEmail);
        var token = await ReadAntiforgeryAsync(browser, "/Usuarios/Create");
        var response = await browser.PostAsync("/Usuarios/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Nome"] = "Cliente criado pelo administrador",
            ["Email"] = "novo-web@tests.example",
            ["Telefone"] = "11988888888",
            ["Senha"] = TestData.Password,
            ["confirmarSenha"] = TestData.Password,
            ["TipoUsuario"] = "Admin"
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var user = await factory.WithDatabaseAsync(db => db.Usuarios.AsNoTracking().SingleAsync(u => u.Email == "novo-web@tests.example"));
        Assert.Equal("Cliente", user.TipoUsuario);
        Assert.NotEqual(TestData.Password, user.Senha);
        Assert.Equal(PasswordVerificationResult.Success,
            new PasswordHasher<Usuario>().VerifyHashedPassword(user, user.Senha, TestData.Password));
    }

    [Fact]
    public async Task Web_recovery_requires_real_code_and_invalidates_previous_cookie()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        await LoginAsync(browser, TestData.ClientEmail);
        var known = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email = TestData.ClientEmail });
        var unknown = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email = "ausente@tests.example" });
        Assert.Equal(HttpStatusCode.OK, known.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        var genericResponse = await known.Content.ReadAsStringAsync();
        Assert.Equal(genericResponse, await unknown.Content.ReadAsStringAsync());
        var code = factory.Emails.LastCodeFor(TestData.ClientEmail);
        Assert.DoesNotContain(code, genericResponse);
        Assert.Single(factory.Emails.Messages);

        var missing = await browser.PostAsJsonAsync("/Account/RedefinirSenha", new
        {
            email = TestData.ClientEmail, novaSenha = "NovaSenhaWeb123!"
        });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var completed = await browser.PostAsJsonAsync("/Account/RedefinirSenha", new
        {
            email = TestData.ClientEmail, codigo = code, novaSenha = "NovaSenhaWeb123!"
        });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/Home/Index")).StatusCode);

        using var newBrowser = factory.CreateBrowser();
        await LoginAsync(newBrowser, TestData.ClientEmail, "NovaSenhaWeb123!");
        Assert.Equal(HttpStatusCode.OK, (await newBrowser.GetAsync("/Home/Index")).StatusCode);
        var replay = await newBrowser.PostAsJsonAsync("/Account/RedefinirSenha", new
        {
            email = TestData.ClientEmail, codigo = code, novaSenha = "OutraSenhaWeb123!"
        });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("role")]
    public async Task Cookie_is_rejected_after_account_status_or_role_changes(string change)
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        using var browser = factory.CreateBrowser();
        await LoginAsync(browser, TestData.ClientEmail);
        await factory.WithDatabaseAsync(async db =>
        {
            var user = await db.Usuarios.SingleAsync(u => u.UsuarioId == TestData.ClientId);
            if (change == "inactive") user.Ativo = false;
            else user.TipoUsuario = "Admin";
            return await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync("/Home/Index")).StatusCode);
    }

    private static async Task LoginAsync(HttpClient browser, string email, string password = TestData.Password)
    {
        var response = await browser.PostAsync("/Account/Autenticar", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["usuario"] = email, ["senha"] = password
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var cookies));
        Assert.Contains(cookies, cookie => cookie.Contains(".AspNetCore.Cookies=", StringComparison.Ordinal));
    }

    private static async Task<string> ReadAntiforgeryAsync(HttpClient browser, string path)
    {
        var response = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var match = Regex.Match(html,
            "<input\\b(?=[^>]*\\bname=\"__RequestVerificationToken\")(?=[^>]*\\bvalue=\"([^\"]+)\")[^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        Assert.True(match.Success, "O formulário deve fornecer um token antifalsificação real.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
}
