extern alias Api;
extern alias Web;

using System.Data;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BarberShop.Data;
using BarberShop.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using IEmailSender = BarberShop.Authentication.IEmailSender;

namespace BarberShop.Tests;

public sealed class RestrictedSqlServerIntegrationTests
{
    [Fact]
    public async Task Api_and_web_run_with_restricted_login_for_auth_recovery_appointments_and_procedures()
    {
        var adminConnection = Environment.GetEnvironmentVariable("BARBERSHOP_TEST_SQLSERVER_ADMIN");
        var restrictedConnection = Environment.GetEnvironmentVariable("BARBERSHOP_TEST_SQLSERVER_RESTRICTED");
        if (string.IsNullOrWhiteSpace(adminConnection) || string.IsNullOrWhiteSpace(restrictedConnection))
            Assert.Skip("Defina BARBERSHOP_TEST_SQLSERVER_ADMIN e BARBERSHOP_TEST_SQLSERVER_RESTRICTED para um banco descartável.");

        var admin = new SqlConnectionStringBuilder(adminConnection!);
        var restricted = new SqlConnectionStringBuilder(restrictedConnection!);
        var explicitlyAllowedDatabase = Environment.GetEnvironmentVariable("BARBERSHOP_TEST_SQLSERVER_ALLOW_DATABASE");
        Assert.True(
            admin.InitialCatalog.StartsWith("BarberShopPr34Tests", StringComparison.Ordinal) ||
            string.Equals(admin.InitialCatalog, explicitlyAllowedDatabase, StringComparison.OrdinalIgnoreCase),
            $"Banco '{admin.InitialCatalog}' não é descartável. Para autorizar explicitamente este banco, defina BARBERSHOP_TEST_SQLSERVER_ALLOW_DATABASE com o nome exato.");
        Assert.Equal(admin.InitialCatalog, restricted.InitialCatalog);
        Assert.True(string.IsNullOrEmpty(admin.AttachDBFilename));
        Assert.True(string.IsNullOrEmpty(restricted.AttachDBFilename));
        Assert.Equal("barber_app_user", restricted.UserID, ignoreCase: true);
        Assert.False(string.Equals(admin.UserID, restricted.UserID, StringComparison.OrdinalIgnoreCase));

        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(adminConnection).Options;
        await using var adminDb = new AppDbContext(options);
        var applied = await adminDb.Database.GetAppliedMigrationsAsync(ct);
        Assert.Contains("20261123122614_ProvisionarBarberAppRole", applied);
        Assert.Contains("20261123131051_CorrigirRetornoIdCriarAgendamento", applied);
        Assert.Contains("20261123132653_PreservarConfirmadoEFusoBrtNaProcedure", applied);
        Assert.Contains("20261123140713_CriarProcedureAgendamentosPorBarbeiro", applied);

        var suffix = Guid.NewGuid().ToString("N");
        var apiEmail = $"api-restricted-{suffix}@tests.example";
        var webEmail = $"web-restricted-{suffix}@tests.example";
        var barberName = $"Barbeiro restrito {suffix}";
        var category = new CategoriaServico { Nome = $"Categoria {suffix}", Ativo = true };
        var barber = new Barbeiro { Nome = barberName, Iniciais = "RSTR", Ativo = true };
        var service = new Servico
        {
            Nome = $"Serviço {suffix}", Categoria = category, Preco = 45m, DuracaoMinutos = 30, Ativo = true
        };
        adminDb.AddRange(category, barber, service);
        var webUser = new Usuario
        {
            Nome = "Usuário Web restrito",
            Email = webEmail,
            Telefone = "11999999999",
            TipoUsuario = "Cliente",
            Ativo = true
        };
        webUser.Senha = new PasswordHasher<Usuario>().HashPassword(webUser, TestData.Password);
        adminDb.Usuarios.Add(webUser);

        await using var api = new RestrictedApiFactory(restrictedConnection!);
        await using var web = new RestrictedWebFactory(restrictedConnection!);
        try
        {
            await adminDb.SaveChangesAsync(ct);
            await AssertRestrictedPermissionsAsync(restrictedConnection!, ct);
            await AssertApplicationLoginAsync(api.Services, ct);
            await AssertApplicationLoginAsync(web.Services, ct);

            using var apiClient = api.CreateClient(new() { AllowAutoRedirect = false });
            using var registration = await apiClient.PostAsJsonAsync("/api/auth/cadastro", new
            {
                nome = "Cliente API restrito", email = apiEmail, telefone = "11988887777", senha = TestData.Password
            }, ct);
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);

            using var resetRequest = await apiClient.PostAsJsonAsync("/api/auth/esqueci-senha", new { email = apiEmail }, ct);
            Assert.Equal(HttpStatusCode.OK, resetRequest.StatusCode);
            var apiCode = api.Emails.LastCodeFor(apiEmail);
            using var apiReset = await apiClient.PostAsJsonAsync("/api/auth/redefinir-senha", new
            {
                email = apiEmail, codigo = apiCode, novaSenha = "NovaSenhaRestrita123!"
            }, ct);
            Assert.Equal(HttpStatusCode.OK, apiReset.StatusCode);

            using var apiLogin = await apiClient.PostAsJsonAsync("/api/auth/login", new
            {
                email = apiEmail, senha = "NovaSenhaRestrita123!"
            }, ct);
            Assert.Equal(HttpStatusCode.OK, apiLogin.StatusCode);
            var apiLoginBody = await apiLogin.Content.ReadFromJsonAsync<JsonElement>(ct);
            apiClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", apiLoginBody.GetProperty("token").GetString());

            var futureLocal = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"))
                .Date.AddDays(4).AddHours(14);
            using var appointmentResponse = await apiClient.PostAsJsonAsync("/api/agendamentos", new
            {
                servicoId = service.ServicoId,
                barbeiroId = barber.BarbeiroId,
                dataHora = DateTime.SpecifyKind(futureLocal, DateTimeKind.Unspecified),
                observacoes = "Teste de login restrito"
            }, ct);
            Assert.Equal(HttpStatusCode.Created, appointmentResponse.StatusCode);
            var appointment = await appointmentResponse.Content.ReadFromJsonAsync<JsonElement>(ct);
            var appointmentId = appointment.GetProperty("agendamentoId").GetInt32();
            Assert.True(appointmentId > 0);

            using var browser = web.CreateBrowser();
            using var webLogin = await browser.PostAsync("/Account/Autenticar",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["usuario"] = webEmail, ["senha"] = TestData.Password
                }), ct);
            Assert.Equal(HttpStatusCode.Redirect, webLogin.StatusCode);
            using var webUserDetails = await browser.GetAsync("/Account/UsuarioLogado", ct);
            Assert.Equal(HttpStatusCode.OK, webUserDetails.StatusCode);

            using var webResetRequest = await browser.PostAsJsonAsync("/Account/SolicitarRedefinicao", new { email = webEmail }, ct);
            Assert.Equal(HttpStatusCode.OK, webResetRequest.StatusCode);
            var webCode = web.Emails.LastCodeFor(webEmail);
            using var webReset = await browser.PostAsJsonAsync("/Account/RedefinirSenha", new
            {
                email = webEmail, codigo = webCode, novaSenha = "NovaSenhaWebRestrita123!"
            }, ct);
            Assert.Equal(HttpStatusCode.OK, webReset.StatusCode);

            using var procedureConnection = new SqlConnection(restrictedConnection);
            await procedureConnection.OpenAsync(ct);
            var apiUserId = await adminDb.Usuarios.AsNoTracking()
                .Where(user => user.Email == apiEmail).Select(user => user.UsuarioId).SingleAsync(ct);
            var procedureDate = DateTime.SpecifyKind(futureLocal.AddHours(2), DateTimeKind.Unspecified);
            int procedureId;
            using (var create = new SqlCommand("dbo.sp_CriarAgendamento", procedureConnection)
                   { CommandType = CommandType.StoredProcedure })
            {
                create.Parameters.Add("@UsuarioId", SqlDbType.Int).Value = apiUserId;
                create.Parameters.Add("@BarbeiroId", SqlDbType.Int).Value = barber.BarbeiroId;
                create.Parameters.Add("@ServicoId", SqlDbType.Int).Value = service.ServicoId;
                create.Parameters.Add("@DataHora", SqlDbType.DateTime2).Value = procedureDate;
                create.Parameters.Add("@ValorTotal", SqlDbType.Decimal).Value = 45m;
                create.Parameters.Add("@NomeCliente", SqlDbType.VarChar, 150).Value = "Cliente API restrito";
                create.Parameters.Add("@TelefoneCliente", SqlDbType.VarChar, 20).Value = "11988887777";
                procedureId = Assert.IsType<int>(await create.ExecuteScalarAsync(ct));
            }
            Assert.True(procedureId > 0);

            const string createdAppointmentSql = """
                SELECT Status, DataHora,
                       DATEDIFF(SECOND, DataCriacao,
                           CONVERT(datetime2(7), SYSUTCDATETIME() AT TIME ZONE 'UTC'
                               AT TIME ZONE 'E. South America Standard Time'))
                FROM dbo.Agendamento
                WHERE AgendamentoId = @AgendamentoId;
                """;
            using (var verify = new SqlCommand(createdAppointmentSql, procedureConnection))
            {
                verify.Parameters.Add("@AgendamentoId", SqlDbType.Int).Value = procedureId;
                await using var reader = await verify.ExecuteReaderAsync(ct);
                Assert.True(await reader.ReadAsync(ct));
                Assert.Equal("Confirmado", reader.GetString(0));
                Assert.Equal(procedureDate, reader.GetDateTime(1));
                Assert.InRange(reader.GetInt32(2), -10, 30);
            }

            using (var list = new SqlCommand("dbo.sp_AgendamentosPorBarbeiro", procedureConnection)
                   { CommandType = CommandType.StoredProcedure })
            {
                list.Parameters.Add("@BarbeiroId", SqlDbType.Int).Value = barber.BarbeiroId;
                list.Parameters.Add("@Data", SqlDbType.Date).Value = procedureDate.Date;
                await using var reader = await list.ExecuteReaderAsync(ct);
                var procedureRowFound = false;
                while (await reader.ReadAsync(ct))
                    procedureRowFound |= reader.GetInt32(reader.GetOrdinal("AgendamentoId")) == procedureId;
                Assert.True(procedureRowFound, "O login restrito não conseguiu consultar a procedure de agenda.");
            }

            Assert.True(await adminDb.Agendamentos.AsNoTracking()
                .AnyAsync(item => item.AgendamentoId == appointmentId && item.UsuarioId == apiUserId, ct));
            Assert.Equal(1, await adminDb.PasswordResetCodes.AsNoTracking().CountAsync(code => code.UsuarioId == webUser.UsuarioId, ct));
        }
        finally
        {
            await CleanupAsync(adminConnection!, apiEmail, webEmail, barberName, category.Nome, service.Nome, ct);
        }
    }

    private static async Task AssertApplicationLoginAsync(IServiceProvider services, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var login = await db.Database.SqlQueryRaw<string>("SELECT SUSER_SNAME() AS [Value]").SingleAsync(ct);
        Assert.Equal("barber_app_user", login, ignoreCase: true);
    }

    private static async Task AssertRestrictedPermissionsAsync(string connectionString, CancellationToken ct)
    {
        const string sql = """
            SELECT
                IS_MEMBER(N'db_owner') AS IsDbOwner,
                IS_MEMBER(N'db_datareader') AS IsDbReader,
                IS_MEMBER(N'db_datawriter') AS IsDbWriter,
                HAS_PERMS_BY_NAME(N'dbo.Usuario', N'OBJECT', N'SELECT') AS CanSelectUsers,
                HAS_PERMS_BY_NAME(N'dbo.Usuario', N'OBJECT', N'INSERT') AS CanInsertUsers,
                HAS_PERMS_BY_NAME(N'dbo.Usuario', N'OBJECT', N'UPDATE') AS CanUpdateUsers,
                HAS_PERMS_BY_NAME(N'dbo.Usuario', N'OBJECT', N'DELETE') AS CanDeleteUsers,
                HAS_PERMS_BY_NAME(N'dbo.PasswordResetCode', N'OBJECT', N'UPDATE') AS CanUpdateResetCodes,
                HAS_PERMS_BY_NAME(N'dbo.sp_CriarAgendamento', N'OBJECT', N'EXECUTE') AS CanCreateAppointments;
            """;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(ct);
        Assert.True(await reader.ReadAsync(ct));
        Assert.Equal(0, reader.GetInt32(0));
        Assert.Equal(0, reader.GetInt32(1));
        Assert.Equal(0, reader.GetInt32(2));
        Assert.Equal(1, reader.GetInt32(3));
        Assert.Equal(1, reader.GetInt32(4));
        Assert.Equal(1, reader.GetInt32(5));
        Assert.Equal(0, reader.GetInt32(6));
        Assert.Equal(1, reader.GetInt32(7));
        Assert.Equal(1, reader.GetInt32(8));
    }

    private static async Task CleanupAsync(
        string connectionString,
        string apiEmail,
        string webEmail,
        string barberName,
        string categoryName,
        string serviceName,
        CancellationToken ct)
    {
        const string sql = """
            DELETE h
            FROM dbo.AgendamentoHistorico h
            INNER JOIN dbo.Agendamento a ON a.AgendamentoId = h.AgendamentoId
            WHERE a.UsuarioId IN (SELECT UsuarioId FROM dbo.Usuario WHERE Email IN (@ApiEmail, @WebEmail));
            DELETE FROM dbo.PasswordResetCode
            WHERE UsuarioId IN (SELECT UsuarioId FROM dbo.Usuario WHERE Email IN (@ApiEmail, @WebEmail));
            DELETE FROM dbo.Agendamento
            WHERE UsuarioId IN (SELECT UsuarioId FROM dbo.Usuario WHERE Email IN (@ApiEmail, @WebEmail));
            DELETE FROM dbo.Usuario WHERE Email IN (@ApiEmail, @WebEmail);
            DELETE FROM dbo.Servico WHERE Nome = @ServiceName;
            DELETE FROM dbo.Barbeiro WHERE Nome = @BarberName;
            DELETE FROM dbo.CategoriaServico WHERE Nome = @CategoryName;
            """;
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@ApiEmail", SqlDbType.NVarChar, 150).Value = apiEmail;
        command.Parameters.Add("@WebEmail", SqlDbType.NVarChar, 150).Value = webEmail;
        command.Parameters.Add("@ServiceName", SqlDbType.NVarChar, 100).Value = serviceName;
        command.Parameters.Add("@BarberName", SqlDbType.NVarChar, 100).Value = barberName;
        command.Parameters.Add("@CategoryName", SqlDbType.NVarChar, 50).Value = categoryName;
        await command.ExecuteNonQueryAsync(ct);
    }

    private sealed class RestrictedApiFactory(string connection) : WebApplicationFactory<Api::Program>
    {
        public CapturingEmailSender Emails { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RestrictedConnection"] = connection,
                ["Jwt:Key"] = ApiFactory.JwtKey,
                ["Jwt:Issuer"] = ApiFactory.JwtIssuer,
                ["Jwt:Audience"] = ApiFactory.JwtAudience,
                ["Jwt:ExpirationMinutes"] = "60"
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(Emails);
            });
        }
    }

    private sealed class RestrictedWebFactory(string connection) : WebApplicationFactory<Web::Program>
    {
        public CapturingEmailSender Emails { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RestrictedConnection"] = connection
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(Emails);
            });
        }

        public HttpClient CreateBrowser() => CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true
        });
    }
}
