extern alias Api;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BarberShop.Authentication;
using BarberShop.Data;
using BarberShop.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace BarberShop.Tests;

public sealed class SqlServerIntegrationTests
{
    [Fact]
    public async Task Real_sql_server_preserves_triggers_while_api_creates_rejects_conflict_and_cancels()
    {
        var connection = Environment.GetEnvironmentVariable("BARBERSHOP_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(connection))
            Assert.Skip("Defina BARBERSHOP_TEST_SQLSERVER para um banco descartável já migrado com prefixo BarberShopPr34Tests.");

        var parsed = new SqlConnectionStringBuilder(connection!);
        Assert.True(parsed.InitialCatalog.StartsWith("BarberShopPr34Tests", StringComparison.Ordinal),
            "Este teste só aceita um banco descartável com prefixo BarberShopPr34Tests.");
        Assert.True(string.IsNullOrEmpty(parsed.AttachDBFilename), "O teste não aceita anexar arquivos de banco.");

        var ct = TestContext.Current.CancellationToken;
        await using var factory = new SqlServerApiFactory(connection!);
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // O banco e suas migrations são preparados pelo operador. O teste não cria,
        // remove ou altera o schema, e nunca desabilita os gatilhos dos colegas.
        var migrations = (await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        Assert.Contains("20261102052943_AdicionaTriggerValidaAgendamento", migrations);
        Assert.Contains("20261102053524_AdicionaHistoricoETriggerStatus", migrations);
        Assert.Contains("20261102055237_AdicionaIndiceBarbeiroDataHora", migrations);
        Assert.Contains("20261022051322_RecuperacaoSenha", migrations);
        Assert.True(migrations.Length >= 8);
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM sys.triggers WHERE parent_id = OBJECT_ID(N'dbo.Agendamento') " +
            "AND name IN (N'trg_ValidaAgendamento', N'trg_HistoricoStatusAgendamento') AND is_disabled = 0").SingleAsync(ct));
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Agendamento') " +
            "AND name = N'IX_Agendamento_BarbeiroId_DataHora' AND is_disabled = 0").SingleAsync(ct));

        // Cada execução usa suas próprias contas e referências. Os dados ficam no
        // banco descartável para auditoria; não removemos histórico após o teste.
        var suffix = Guid.NewGuid().ToString("N");
        var user = new Usuario
        {
            Nome = "Cliente SQL " + suffix, Email = $"sql-{suffix}@tests.example",
            Telefone = "11999999999", TipoUsuario = "Cliente", Ativo = true,
            DataCadastro = factory.Clock.GetUtcNow().UtcDateTime
        };
        user.Senha = new PasswordHasher<Usuario>().HashPassword(user, TestData.Password);
        var category = new CategoriaServico { Nome = "SQL " + suffix, Ativo = true };
        var barber = new Barbeiro { Nome = "Barbeiro SQL " + suffix, Iniciais = "SQL", Ativo = true };
        var service = new Servico { Nome = "Corte SQL " + suffix, Categoria = category, Preco = 45m, DuracaoMinutos = 45, Ativo = true };
        db.Usuarios.Add(user);
        db.Barbeiros.Add(barber);
        db.Servicos.Add(service);
        await db.SaveChangesAsync(ct);

        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = user.Email, senha = TestData.Password }, ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var loginBody = await login.Content.ReadFromJsonAsync<JsonElement>(ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody.GetProperty("token").GetString());

        var localNow = TimeZoneInfo.ConvertTime(factory.Clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).DateTime;
        var when = DateTime.SpecifyKind(localNow.Date.AddDays(3).AddHours(14), DateTimeKind.Unspecified);
        object Payload(DateTime date) => new
        {
            servicoId = service.ServicoId, barbeiroId = barber.BarbeiroId, dataHora = date,
            observacoes = "Integração das issues de Guilherme"
        };

        using var created = await client.PostAsJsonAsync("/api/agendamentos", Payload(when), ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>(ct);
        var id = body.GetProperty("agendamentoId").GetInt32();
        Assert.True(id > 0);
        Assert.EndsWith($"/api/agendamentos/{id}", created.Headers.Location.ToString());
        Assert.Equal("Confirmado", body.GetProperty("status").GetString());
        Assert.Equal(45m, body.GetProperty("valorTotal").GetDecimal());
        Assert.Equal(user.Nome, body.GetProperty("nomeCliente").GetString());
        Assert.Equal(user.Telefone, body.GetProperty("telefoneCliente").GetString());
        var reservedName = body.GetProperty("nomeCliente").GetString();
        var reservedPhone = body.GetProperty("telefoneCliente").GetString();
        using var fetched = await client.GetAsync(created.Headers.Location, ct);
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        Assert.True(await db.Agendamentos.AsNoTracking().AnyAsync(a => a.AgendamentoId == id && a.UsuarioId == user.UsuarioId, ct));

        using var overlap = await client.PostAsJsonAsync("/api/agendamentos", Payload(when.AddMinutes(15)), ct);
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        using var past = await client.PostAsJsonAsync("/api/agendamentos", Payload(localNow.AddDays(-1)), ct);
        Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);

        user.Nome = "Perfil SQL alterado " + suffix;
        user.Telefone = "11988887777";
        await db.SaveChangesAsync(ct);
        using var updated = await client.PutAsJsonAsync($"/api/agendamentos/{id}", Payload(when.AddHours(2)), ct);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedBody = await updated.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(when.AddHours(2), updatedBody.GetProperty("dataHora").GetDateTime());
        Assert.Equal(reservedName, updatedBody.GetProperty("nomeCliente").GetString());
        Assert.Equal(reservedPhone, updatedBody.GetProperty("telefoneCliente").GetString());
        var savedAppointment = await db.Agendamentos.AsNoTracking().SingleAsync(a => a.AgendamentoId == id, ct);
        Assert.Equal(reservedName, savedAppointment.NomeCliente);
        Assert.Equal(reservedPhone, savedAppointment.TelefoneCliente);

        using var stranger = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        var strangerEmail = $"outro-{suffix}@tests.example";
        using var registered = await stranger.PostAsJsonAsync("/api/auth/cadastro", new
        {
            nome = "Outro cliente SQL", email = strangerEmail, telefone = "11999999999", senha = TestData.Password
        }, ct);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        using var strangerLogin = await stranger.PostAsJsonAsync("/api/auth/login", new { email = strangerEmail, senha = TestData.Password }, ct);
        Assert.Equal(HttpStatusCode.OK, strangerLogin.StatusCode);
        var strangerBody = await strangerLogin.Content.ReadFromJsonAsync<JsonElement>(ct);
        stranger.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", strangerBody.GetProperty("token").GetString());
        using var foreignUpdate = await stranger.PutAsJsonAsync($"/api/agendamentos/{id}", Payload(when.AddHours(3)), ct);
        Assert.Equal(HttpStatusCode.Forbidden, foreignUpdate.StatusCode);
        using var foreignCancel = await stranger.PostAsync($"/api/agendamentos/{id}/cancelar", null, ct);
        Assert.Equal(HttpStatusCode.Forbidden, foreignCancel.StatusCode);

        using var canceled = await client.PostAsync($"/api/agendamentos/{id}/cancelar", null, ct);
        Assert.Equal(HttpStatusCode.NoContent, canceled.StatusCode);
        Assert.True(await db.Agendamentos.AsNoTracking().AnyAsync(a => a.AgendamentoId == id && a.Status == "Cancelado", ct));

        // A tabela física é singular. Não usamos o DbSet legado que mapeia o plural,
        // nem alteramos esse mapeamento para fazer a prova do gatilho passar.
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS [Value] FROM dbo.AgendamentoHistorico WHERE AgendamentoId = @id " +
            "AND StatusAntigo = N'Confirmado' AND StatusNovo = N'Cancelado'", new SqlParameter("@id", id)).SingleAsync(ct));
        Assert.Equal(1, await db.Agendamentos.AsNoTracking().CountAsync(a => a.UsuarioId == user.UsuarioId, ct));
    }

    private sealed class SqlServerApiFactory(string connection) : WebApplicationFactory<Api::Program>
    {
        public TestClock Clock { get; } = new(DateTimeOffset.UtcNow);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connection,
                ["Database:ApplyMigrations"] = "false", ["Jwt:Key"] = ApiFactory.JwtKey,
                ["Jwt:Issuer"] = ApiFactory.JwtIssuer, ["Jwt:Audience"] = ApiFactory.JwtAudience,
                ["Jwt:ExpirationMinutes"] = "60"
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connection));
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(new CapturingEmailSender());
            });
        }
    }
}
