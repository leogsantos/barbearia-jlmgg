using System.Net;
using System.Text.RegularExpressions;
using BarberShop.Authentication;
using BarberShop.Data;
using BarberShop.Models;
using BarberShop.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BarberShop.Tests;

public sealed class AuthReviewTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Legacy_conversion_or_rehash_cannot_overwrite_a_password_reset(bool legacy)
    {
        await using var database = await AuthDatabase.CreateAsync(legacy);
        var code = await database.RequestCodeAsync();
        using var loginContext = database.CreateContext();
        var hasher = new InterleavingHasher(() =>
            database.ResetAsync(code, "SenhaRedefinida123!").GetAwaiter().GetResult());

        // A recuperação termina depois que o login leu a conta, mas antes do UPDATE
        // do novo hash. A ordem é controlada, sem threads, sleeps ou corrida aleatória.
        var result = await database.Auth(loginContext, hasher).AutenticarAsync(TestData.ClientEmail, TestData.Password);

        Assert.Null(result);
        await database.AssertPasswordAsync("SenhaRedefinida123!", TestData.Password);
    }

    [Fact]
    public async Task Successful_legacy_conversion_synchronizes_the_tracked_password()
    {
        await using var database = await AuthDatabase.CreateAsync(legacy: true);
        using var context = database.CreateContext();
        var user = await database.Auth(context).AutenticarAsync(TestData.ClientEmail, TestData.Password);
        Assert.NotNull(user);
        Assert.NotEqual(TestData.Password, user.Senha);
        Assert.Equal(user.Senha, context.Entry(user).Property(u => u.Senha).OriginalValue);
        Assert.False(context.Entry(user).Property(u => u.Senha).IsModified);
        user.Telefone = "11988887777";
        await context.SaveChangesAsync();
        await database.AssertPasswordAsync(TestData.Password);
    }

    [Fact]
    public async Task Stored_identity_hash_is_not_accepted_as_the_password()
    {
        await using var database = await AuthDatabase.CreateAsync();
        using var context = database.CreateContext();
        var stored = await context.Usuarios.Select(u => u.Senha).SingleAsync();
        Assert.Null(await database.Auth(context).AutenticarAsync(TestData.ClientEmail, stored));
    }

    [Fact]
    public async Task A_code_consumed_by_another_reset_cannot_overwrite_the_winning_password()
    {
        await using var database = await AuthDatabase.CreateAsync();
        var code = await database.RequestCodeAsync();
        using var context = database.CreateContext();
        var hasher = new InterleavingHasher(() =>
            database.ResetAsync(code, "SenhaDaPrimeira123!").GetAwaiter().GetResult());

        var error = await Assert.ThrowsAsync<RegraNegocioException>(() =>
            database.Auth(context, hasher).RedefinirSenhaAsync(TestData.ClientEmail, code, "SenhaDaSegunda123!"));

        Assert.Equal(400, error.StatusCode);
        await database.AssertPasswordAsync("SenhaDaPrimeira123!", "SenhaDaSegunda123!");
    }

    [Fact]
    public async Task A_new_request_invalidates_a_reset_that_already_read_the_old_code()
    {
        await using var database = await AuthDatabase.CreateAsync();
        var oldCode = await database.RequestCodeAsync();
        database.Clock.Advance(TimeSpan.FromMinutes(2));
        using var context = database.CreateContext();
        var hasher = new InterleavingHasher(() => database.RequestCodeAsync().GetAwaiter().GetResult());
        var error = await Assert.ThrowsAsync<RegraNegocioException>(() =>
            database.Auth(context, hasher).RedefinirSenhaAsync(TestData.ClientEmail, oldCode, "SenhaAntigaOperacao123!"));
        Assert.Equal(400, error.StatusCode);

        var newCode = database.Emails.LastCodeFor(TestData.ClientEmail);
        await database.ResetAsync(newCode, "SenhaComNovoCodigo123!");
        await database.AssertPasswordAsync("SenhaComNovoCodigo123!", "SenhaAntigaOperacao123!");
    }

    [Fact]
    public async Task Five_wrong_attempts_block_even_the_correct_code()
    {
        await using var database = await AuthDatabase.CreateAsync();
        var code = await database.RequestCodeAsync();
        for (var attempt = 0; attempt < 5; attempt++)
            await Assert.ThrowsAsync<RegraNegocioException>(() => database.ResetAsync("000000", "SenhaTentativa123!"));
        await Assert.ThrowsAsync<RegraNegocioException>(() => database.ResetAsync(code, "SenhaTentativa123!"));

        using var context = database.CreateContext();
        var record = await context.PasswordResetCodes.SingleAsync();
        Assert.Equal(5, record.Tentativas);
        Assert.NotNull(record.UtilizadoEmUtc);
        await database.AssertPasswordAsync(TestData.Password, "SenhaTentativa123!");
    }

    [Fact]
    public async Task Smtp_failure_invalidates_the_undelivered_code_without_disclosing_the_account()
    {
        await using var database = await AuthDatabase.CreateAsync();
        using var context = database.CreateContext();
        await database.Auth(context, sender: new FailingEmailSender()).SolicitarRedefinicaoAsync(TestData.ClientEmail);
        var record = await context.PasswordResetCodes.SingleAsync();
        Assert.NotNull(record.UtilizadoEmUtc);
        Assert.Empty(database.Emails.Messages);
        await database.AssertPasswordAsync(TestData.Password);
    }

    [Fact]
    public async Task Code_created_during_email_change_does_not_recover_the_new_address()
    {
        await using var database = await AuthDatabase.CreateAsync();
        using var requestContext = database.CreateContext();
        const string newEmail = "endereco-alterado@tests.example";
        var hasher = new InterleavingHasher(() =>
        {
            using var editContext = database.CreateContext();
            editContext.Usuarios.Where(u => u.UsuarioId == TestData.ClientId)
                .ExecuteUpdate(update => update.SetProperty(u => u.Email, newEmail));
        });
        await database.Auth(requestContext, hasher).SolicitarRedefinicaoAsync(TestData.ClientEmail);
        var code = database.Emails.LastCodeFor(TestData.ClientEmail);
        using var resetContext = database.CreateContext();
        var error = await Assert.ThrowsAsync<RegraNegocioException>(() =>
            database.Auth(resetContext).RedefinirSenhaAsync(newEmail, code, "SenhaDoEnderecoAntigo123!"));
        Assert.Equal(400, error.StatusCode);
        await database.AssertPasswordAsync(TestData.Password, "SenhaDoEnderecoAntigo123!");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task User_deletion_preserves_history_and_deactivates_accounts_without_history(bool hasHistory)
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        if (hasHistory)
            await factory.WithDatabaseAsync(async db =>
            {
                db.Agendamentos.Add(new Agendamento
                {
                    UsuarioId = TestData.ClientId, BarbeiroId = 1, ServicoId = 1,
                    DataHora = new DateTime(2026, 11, 1, 10, 0, 0), NomeCliente = "Cliente com histórico",
                    TelefoneCliente = "11999999999", Status = "Confirmado"
                });
                return await db.SaveChangesAsync();
            });
        using var browser = factory.CreateBrowser();
        await LoginAdminAsync(browser);
        var token = await AntiforgeryAsync(browser, $"/Usuarios/Delete/{TestData.ClientId}");
        using var response = await browser.PostAsync($"/Usuarios/Delete/{TestData.ClientId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(hasHistory ? HttpStatusCode.Conflict : HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await factory.WithDatabaseAsync(db => db.Usuarios.AnyAsync(u => u.UsuarioId == TestData.ClientId)));
        Assert.Equal(hasHistory, await factory.WithDatabaseAsync(db =>
            db.Usuarios.Where(u => u.UsuarioId == TestData.ClientId).Select(u => u.Ativo).SingleAsync()));
        Assert.Equal(hasHistory ? 1 : 0, await factory.WithDatabaseAsync(db => db.Agendamentos.CountAsync()));
    }

    [Fact]
    public async Task Changing_the_account_email_invalidates_codes_sent_to_the_previous_address()
    {
        await using var factory = new WebFactory();
        await factory.InitializeDatabaseAsync();
        await factory.WithDatabaseAsync(async db =>
        {
            var user = await db.Usuarios.SingleAsync(u => u.UsuarioId == TestData.ClientId);
            db.PasswordResetCodes.Add(new PasswordResetCode
            {
                UsuarioId = user.UsuarioId, CodigoHash = new PasswordHasher<Usuario>().HashPassword(user, "123456"),
                CriadoEmUtc = factory.Clock.GetUtcNow(), ExpiraEmUtc = factory.Clock.GetUtcNow().AddMinutes(15)
            });
            return await db.SaveChangesAsync();
        });
        using var browser = factory.CreateBrowser();
        await LoginAdminAsync(browser);
        var token = await AntiforgeryAsync(browser, $"/Usuarios/Edit/{TestData.ClientId}");
        using var response = await browser.PostAsync($"/Usuarios/Edit/{TestData.ClientId}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token, ["UsuarioId"] = TestData.ClientId.ToString(),
                ["Nome"] = "Cliente com novo e-mail", ["Email"] = "novo-endereco@tests.example",
                ["Telefone"] = "11999999999", ["Ativo"] = "true"
            }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(await factory.WithDatabaseAsync(db => db.PasswordResetCodes.Select(c => c.UtilizadoEmUtc).SingleAsync()));
    }

    private static async Task LoginAdminAsync(HttpClient browser)
    {
        using var response = await browser.PostAsync("/Account/Autenticar", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["usuario"] = TestData.AdminEmail, ["senha"] = TestData.Password
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static async Task<string> AntiforgeryAsync(HttpClient browser, string path)
    {
        using var response = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var match = Regex.Match(html,
            "<input\\b(?=[^>]*\\bname=\"__RequestVerificationToken\")(?=[^>]*\\bvalue=\"([^\"]+)\")[^>]*>");
        Assert.True(match.Success);
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    // O callback força uma segunda operação exatamente entre a leitura e a escrita
    // da primeira. Usamos o PasswordHasher real para manter o formato e a verificação.
    private sealed class InterleavingHasher(Action beforeHash) : IPasswordHasher<Usuario>
    {
        private readonly PasswordHasher<Usuario> inner = new(Options.Create(new PasswordHasherOptions { IterationCount = 200_000 }));
        private Action? callback = beforeHash;
        public string HashPassword(Usuario user, string password)
        {
            var action = callback;
            callback = null;
            action?.Invoke();
            return inner.HashPassword(user, password);
        }
        public PasswordVerificationResult VerifyHashedPassword(Usuario user, string hashedPassword, string providedPassword) =>
            inner.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }

    private sealed class FailingEmailSender : IEmailSender
    {
        public Task EnviarAsync(string destinatario, string assunto, string corpo, CancellationToken ct = default) =>
            Task.FromException(new IOException("Transporte de teste indisponível."));
    }

    private sealed class AuthDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:;Foreign Keys=True");
        public TestClock Clock { get; } = new(new DateTimeOffset(2026, 10, 22, 12, 0, 0, TimeSpan.Zero));
        public CapturingEmailSender Emails { get; } = new();

        public static async Task<AuthDatabase> CreateAsync(bool legacy = false)
        {
            var database = new AuthDatabase();
            await database.connection.OpenAsync();
            using var db = database.CreateContext();
            await db.Database.EnsureCreatedAsync();
            var user = new Usuario
            {
                UsuarioId = TestData.ClientId, Nome = "Cliente da revisão", Email = TestData.ClientEmail,
                Telefone = "11999999999", TipoUsuario = "Cliente", Ativo = true,
                DataCadastro = database.Clock.GetUtcNow().UtcDateTime
            };
            user.Senha = legacy ? TestData.Password : new PasswordHasher<Usuario>().HashPassword(user, TestData.Password);
            db.Usuarios.Add(user);
            await db.SaveChangesAsync();
            return database;
        }

        public AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        public AuthService Auth(AppDbContext db, IPasswordHasher<Usuario>? hasher = null, IEmailSender? sender = null) =>
            new(db, hasher ?? new PasswordHasher<Usuario>(), sender ?? Emails, Clock);

        public async Task<string> RequestCodeAsync()
        {
            using var db = CreateContext();
            await Auth(db).SolicitarRedefinicaoAsync(TestData.ClientEmail);
            return Emails.LastCodeFor(TestData.ClientEmail);
        }

        public async Task ResetAsync(string code, string password)
        {
            using var db = CreateContext();
            await Auth(db).RedefinirSenhaAsync(TestData.ClientEmail, code, password);
        }

        public async Task AssertPasswordAsync(string expected, string? rejected = null)
        {
            using var db = CreateContext();
            var user = await db.Usuarios.AsNoTracking().SingleAsync();
            var hasher = new PasswordHasher<Usuario>();
            Assert.NotEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.Senha, expected));
            if (rejected is not null)
                Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.Senha, rejected));
        }

        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }
}
