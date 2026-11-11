using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using BarberShop.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

public sealed class AuthenticationTests : ApiTestBase
{
    [Fact]
    public async Task Health_does_not_require_authentication()
    {
        using var response = await Client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_returns_user_and_a_real_token_accepted_by_the_api()
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/login",
            new { email = TestData.ClientEmail, senha = TestData.Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal(TestData.ClientId, body.GetProperty("usuario").GetProperty("usuarioId").GetInt32());
        Assert.Equal("Cliente", body.GetProperty("usuario").GetProperty("tipoUsuario").GetString());
        Assert.True(body.GetProperty("expiraEm").GetDateTimeOffset() > Factory.Clock.GetUtcNow());
        AssertNoSensitiveFields(body);

        using var authenticated = await LoginAsync();
        using var mine = await authenticated.GetAsync("/api/agendamentos/meus");
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
    }

    [Theory]
    [InlineData(TestData.ClientEmail, "SenhaIncorreta123!")]
    [InlineData("naoexiste@tests.example", TestData.Password)]
    [InlineData(TestData.InactiveClientEmail, TestData.Password)]
    public async Task Invalid_or_inactive_credentials_do_not_issue_a_token(string email, string password)
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/login", new { email, senha = password });
        await AssertErrorAsync(response, HttpStatusCode.Unauthorized);
        Assert.False((await JsonAsync(response)).TryGetProperty("token", out _));
    }

    [Fact]
    public async Task Protected_endpoint_without_token_returns_401_without_redirect()
    {
        using var response = await Client.GetAsync("/api/agendamentos/meus");
        await AssertErrorAsync(response, HttpStatusCode.Unauthorized);
        Assert.Null(response.Headers.Location);
        Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("expired")]
    [InlineData("issuer")]
    [InlineData("audience")]
    public async Task Jwt_rejects_bad_signature_expiration_issuer_and_audience(string invalidPart)
    {
        using var login = await Client.PostAsJsonAsync("/api/auth/login",
            new { email = TestData.ClientEmail, senha = TestData.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await JsonAsync(login)).GetProperty("token").GetString()!;
        var invalidToken = ChangeToken(token, invalidPart);
        using var authenticated = Factory.CreateClient(new() { AllowAutoRedirect = false });
        authenticated.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", invalidToken);

        using var response = await authenticated.GetAsync("/api/agendamentos/meus");
        await AssertErrorAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Registration_hashes_password_and_does_not_expose_password_or_hash()
    {
        const string email = "novo@tests.example";
        using var response = await Client.PostAsJsonAsync("/api/auth/cadastro", new
        {
            nome = "Novo cliente", email, telefone = "11988887777", senha = TestData.Password
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        AssertNoSensitiveFields(await JsonAsync(response));
        var saved = await Factory.WithDatabaseAsync(db => db.Usuarios.AsNoTracking().SingleAsync(u => u.Email == email));
        Assert.NotEqual(TestData.Password, saved.Senha);
        Assert.Equal("Cliente", saved.TipoUsuario);
        Assert.NotEqual(PasswordVerificationResult.Failed,
            new PasswordHasher<Usuario>().VerifyHashedPassword(saved, saved.Senha, TestData.Password));
        using var authenticated = await LoginAsync(email);
        using var mine = await authenticated.GetAsync("/api/agendamentos/meus");
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
    }

    [Fact]
    public async Task Registration_rejects_duplicate_email()
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/cadastro", new
        {
            nome = "Duplicado", email = TestData.ClientEmail, telefone = "11988887777", senha = TestData.Password
        });
        await AssertErrorAsync(response, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Registration_cannot_choose_admin_role()
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/cadastro", new
        {
            nome = "Tentativa de admin", email = "papel@tests.example", telefone = "11988887777",
            senha = TestData.Password, tipoUsuario = "Admin"
        });
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        Assert.False(await Factory.WithDatabaseAsync(db => db.Usuarios.AnyAsync(u => u.Email == "papel@tests.example")));
    }

    [Fact]
    public async Task Registration_rejects_short_password()
    {
        using var response = await Client.PostAsJsonAsync("/api/auth/cadastro", new
        {
            nome = "Senha curta", email = "curta@tests.example", telefone = "11988887777", senha = "abc123"
        });
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Reset_request_does_not_reveal_whether_email_exists()
    {
        using var existing = await Client.PostAsJsonAsync("/api/auth/esqueci-senha", new { email = TestData.ClientEmail });
        using var missing = await Client.PostAsJsonAsync("/api/auth/esqueci-senha", new { email = "ausente@tests.example" });
        Assert.Equal(HttpStatusCode.OK, existing.StatusCode);
        Assert.Equal(HttpStatusCode.OK, missing.StatusCode);
        Assert.Equal(await existing.Content.ReadAsStringAsync(), await missing.Content.ReadAsStringAsync());
        Assert.Single(Factory.Emails.Messages);
        Assert.Equal(TestData.ClientEmail, Factory.Emails.Messages.Single().Recipient);
    }

    [Fact]
    public async Task Reset_requires_code_updates_hash_and_code_cannot_be_reused()
    {
        var code = await RequestResetAsync();
        const string newPassword = "NovaSenha123!";
        using var reset = await Client.PostAsJsonAsync("/api/auth/redefinir-senha",
            new { email = TestData.ClientEmail, codigo = code, novaSenha = newPassword });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        AssertNoSensitiveFields(await JsonAsync(reset));

        using var oldLogin = await Client.PostAsJsonAsync("/api/auth/login",
            new { email = TestData.ClientEmail, senha = TestData.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        using var newLogin = await Client.PostAsJsonAsync("/api/auth/login",
            new { email = TestData.ClientEmail, senha = newPassword });
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);

        var saved = await Factory.WithDatabaseAsync(db => db.Usuarios.AsNoTracking()
            .SingleAsync(u => u.UsuarioId == TestData.ClientId));
        Assert.NotEqual(newPassword, saved.Senha);
        Assert.NotEqual(PasswordVerificationResult.Failed,
            new PasswordHasher<Usuario>().VerifyHashedPassword(saved, saved.Senha, newPassword));

        using var reused = await Client.PostAsJsonAsync("/api/auth/redefinir-senha",
            new { email = TestData.ClientEmail, codigo = code, novaSenha = "OutraSenha456!" });
        await AssertErrorAsync(reused, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Reset_rejects_wrong_code_without_changing_password()
    {
        var code = await RequestResetAsync();
        var wrongCode = code == "000000" ? "111111" : "000000";
        using var response = await Client.PostAsJsonAsync("/api/auth/redefinir-senha",
            new { email = TestData.ClientEmail, codigo = wrongCode, novaSenha = "NovaSenha123!" });
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        using var authenticated = await LoginAsync();
    }

    [Fact]
    public async Task Reset_code_is_bound_to_the_requested_user()
    {
        var code = await RequestResetAsync();
        using var response = await Client.PostAsJsonAsync("/api/auth/redefinir-senha",
            new { email = TestData.OtherClientEmail, codigo = code, novaSenha = "NovaSenha123!" });
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
        using var authenticated = await LoginAsync(TestData.OtherClientEmail);
    }

    [Fact]
    public async Task Reset_code_expires_without_waiting_in_real_time()
    {
        var code = await RequestResetAsync();
        Factory.Clock.Advance(TimeSpan.FromMinutes(16));
        using var response = await Client.PostAsJsonAsync("/api/auth/redefinir-senha",
            new { email = TestData.ClientEmail, codigo = code, novaSenha = "NovaSenha123!" });
        await AssertErrorAsync(response, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Password_change_invalidates_an_existing_jwt()
    {
        using var authenticated = await LoginAsync();
        var code = await RequestResetAsync();
        using var reset = await Client.PostAsJsonAsync("/api/auth/redefinir-senha",
            new { email = TestData.ClientEmail, codigo = code, novaSenha = "NovaSenha123!" });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        using var response = await authenticated.GetAsync("/api/agendamentos/meus");
        await AssertErrorAsync(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Client_cannot_create_barber_but_admin_can()
    {
        var request = new { nome = "Novo profissional", iniciais = "NP", telefone = "11988887777", email = "barbeiro@tests.example" };
        using var customer = await LoginAsync();
        using var denied = await customer.PostAsJsonAsync("/api/admin/barbeiros", request);
        await AssertErrorAsync(denied, HttpStatusCode.Forbidden);
        using var admin = await LoginAsync(TestData.AdminEmail);
        using var created = await admin.PostAsJsonAsync("/api/admin/barbeiros", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.True(await Factory.WithDatabaseAsync(db => db.Barbeiros.AnyAsync(b => b.Email == request.email)));
    }

    private static string ChangeToken(string original, string invalidPart)
    {
        var parts = original.Split('.');
        Assert.Equal(3, parts.Length);
        if (invalidPart == "signature")
        {
            var signature = parts[2].ToCharArray();
            var index = signature.Length / 2;
            signature[index] = signature[index] == 'A' ? 'B' : 'A';
            return $"{parts[0]}.{parts[1]}.{new string(signature)}";
        }

        var payloadBytes = Convert.FromBase64String(PadBase64(parts[1]));
        var payload = JsonNode.Parse(payloadBytes)!.AsObject();
        switch (invalidPart)
        {
            case "expired":
                payload["nbf"] = DateTimeOffset.UtcNow.AddHours(-2).ToUnixTimeSeconds();
                payload["exp"] = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds();
                break;
            case "issuer": payload["iss"] = "emissor-incorreto"; break;
            case "audience": payload["aud"] = "audiencia-incorreta"; break;
            default: throw new ArgumentOutOfRangeException(nameof(invalidPart));
        }

        // Reassina mantendo todas as demais claims para testar cada validação separadamente.
        var encodedPayload = Base64Url(Encoding.UTF8.GetBytes(payload.ToJsonString()));
        var content = $"{parts[0]}.{encodedPayload}";
        var signatureBytes = HMACSHA256.HashData(Encoding.UTF8.GetBytes(ApiFactory.JwtKey), Encoding.ASCII.GetBytes(content));
        return $"{content}.{Base64Url(signatureBytes)}";
    }

    private static string Base64Url(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static string PadBase64(string value)
    {
        var converted = value.Replace('-', '+').Replace('_', '/');
        return converted.PadRight((converted.Length + 3) / 4 * 4, '=');
    }
}
