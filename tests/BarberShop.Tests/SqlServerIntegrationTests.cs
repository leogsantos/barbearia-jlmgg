extern alias Api;

using System.Data;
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
    public async Task Stored_procedure_uses_Brasilia_time_when_sql_server_is_UTC()
    {
        var connectionString = Environment.GetEnvironmentVariable("BARBERSHOP_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(connectionString))
            Assert.Skip("Defina BARBERSHOP_TEST_SQLSERVER para um banco descartável já migrado com prefixo BarberShopPr34Tests.");

        var parsed = new SqlConnectionStringBuilder(connectionString!);
        Assert.True(parsed.InitialCatalog.StartsWith("BarberShopPr34Tests", StringComparison.Ordinal),
            "Este teste só aceita um banco descartável com prefixo BarberShopPr34Tests.");
        Assert.True(string.IsNullOrEmpty(parsed.AttachDBFilename), "O teste não aceita anexar arquivos de banco.");

        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connectionString).Options;
        await using var db = new AppDbContext(options);
        var migrations = await db.Database.GetAppliedMigrationsAsync(ct);
        Assert.Contains("20261123031715_AlinharFusoHorarioBrasiliaAgendamento", migrations);

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        using (var timezoneCommand = new SqlCommand("SELECT DATEPART(TZOFFSET, SYSDATETIMEOFFSET())", connection))
        {
            // Fora de UTC (ex.: LocalDB no Brasil) o cenário não reproduz o bug do Docker.
            if ((int)(await timezoneCommand.ExecuteScalarAsync(ct))! != 0)
                Assert.Skip("Este cenário exige SQL Server em UTC, como no Docker.");
        }

        var suffix = Guid.NewGuid().ToString("N");
        var user = new Usuario
        {
            Nome = "Cliente fuso " + suffix,
            Email = $"fuso-{suffix}@tests.example",
            Telefone = "11999999999",
            TipoUsuario = "Cliente",
            Ativo = true
        };
        var category = new CategoriaServico { Nome = "Fuso " + suffix, Ativo = true };
        var barber = new Barbeiro { Nome = "Barbeiro fuso " + suffix, Iniciais = "FUS", Ativo = true };
        var service = new Servico
        {
            Nome = "Serviço fuso " + suffix, Categoria = category, Preco = 45m, DuracaoMinutos = 30, Ativo = true
        };
        db.AddRange(user, category, barber, service);

        try
        {
            await db.SaveChangesAsync(ct);

            var pastTime = DateTime.SpecifyKind((await ReadBrasiliaNowAsync(connection, ct)).AddMinutes(-1), DateTimeKind.Unspecified);
            using (var pastCommand = CreateBookingCommand(connection, user, barber, service, pastTime))
                await Assert.ThrowsAsync<SqlException>(() => pastCommand.ExecuteScalarAsync(ct));

            Assert.Equal(0, await CountTestBookingsAsync(connection, user.UsuarioId, barber.BarbeiroId, ct));

            var futureTime = DateTime.SpecifyKind((await ReadBrasiliaNowAsync(connection, ct)).AddMinutes(1), DateTimeKind.Unspecified);
            int bookingId;
            using (var futureCommand = CreateBookingCommand(connection, user, barber, service, futureTime))
                bookingId = Assert.IsType<int>(await futureCommand.ExecuteScalarAsync(ct));

            Assert.True(bookingId > 0);
            DateTime savedDateTime;
            DateTime savedCreationTime;
            string savedStatus;
            using (var readCommand = new SqlCommand(
                "SELECT DataHora, DataCriacao, Status FROM dbo.Agendamento WHERE AgendamentoId = @Id AND UsuarioId = @UsuarioId",
                connection))
            {
                readCommand.Parameters.Add("@Id", SqlDbType.Int).Value = bookingId;
                readCommand.Parameters.Add("@UsuarioId", SqlDbType.Int).Value = user.UsuarioId;
                await using var reader = await readCommand.ExecuteReaderAsync(ct);
                Assert.True(await reader.ReadAsync(ct), "A procedure retornou um Id sem persistir o agendamento.");
                savedDateTime = reader.GetDateTime(0);
                savedCreationTime = reader.GetDateTime(1);
                savedStatus = reader.GetString(2);
            }

            Assert.Equal(futureTime, savedDateTime);
            Assert.Equal("Confirmado", savedStatus);
            var brasiliaAfterInsert = await ReadBrasiliaNowAsync(connection, ct);
            Assert.InRange((brasiliaAfterInsert - savedCreationTime).TotalSeconds, -5, 120);

            // Remarcar para o passado continua proibido.
            using (var moveToPast = new SqlCommand(
                "UPDATE dbo.Agendamento SET DataHora = @DataHora WHERE AgendamentoId = @Id", connection))
            {
                moveToPast.Parameters.Add("@DataHora", SqlDbType.DateTime2).Value = pastTime;
                moveToPast.Parameters.Add("@Id", SqlDbType.Int).Value = bookingId;
                await Assert.ThrowsAsync<SqlException>(() => moveToPast.ExecuteNonQueryAsync(ct));
            }

            // Atendimento que já passou pode ser atualizado sem mudar a data. O trigger fica
            // desligado só dentro da transação, então volta ligado mesmo se algo falhar.
            using (var insertPast = new SqlCommand("""
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                DISABLE TRIGGER dbo.trg_ValidaAgendamento ON dbo.Agendamento;
                INSERT INTO dbo.Agendamento (UsuarioId, BarbeiroId, ServicoId, DataHora, Status, ValorTotal,
                    NomeCliente, TelefoneCliente, DataCriacao)
                VALUES (@UsuarioId, @BarbeiroId, @ServicoId, DATEADD(DAY, -2, @Agora), 'Confirmado', 45,
                    @Nome, @Telefone, @Agora);
                DECLARE @PastId INT = CAST(SCOPE_IDENTITY() AS INT);
                ENABLE TRIGGER dbo.trg_ValidaAgendamento ON dbo.Agendamento;
                COMMIT;
                SELECT @PastId;
                """, connection))
            {
                insertPast.Parameters.Add("@UsuarioId", SqlDbType.Int).Value = user.UsuarioId;
                insertPast.Parameters.Add("@BarbeiroId", SqlDbType.Int).Value = barber.BarbeiroId;
                insertPast.Parameters.Add("@ServicoId", SqlDbType.Int).Value = service.ServicoId;
                insertPast.Parameters.Add("@Agora", SqlDbType.DateTime2).Value = await ReadBrasiliaNowAsync(connection, ct);
                insertPast.Parameters.Add("@Nome", SqlDbType.NVarChar, 100).Value = user.Nome;
                insertPast.Parameters.Add("@Telefone", SqlDbType.NVarChar, 20).Value = user.Telefone;
                var pastId = (int)(await insertPast.ExecuteScalarAsync(ct))!;

                using var conclude = new SqlCommand(
                    "UPDATE dbo.Agendamento SET Status = 'Concluido' WHERE AgendamentoId = @Id", connection);
                conclude.Parameters.Add("@Id", SqlDbType.Int).Value = pastId;
                Assert.Equal(1, await conclude.ExecuteNonQueryAsync(ct));
            }
        }
        finally
        {
            if (user.UsuarioId > 0)
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM dbo.AgendamentoHistorico WHERE AgendamentoId IN (SELECT AgendamentoId FROM dbo.Agendamento WHERE UsuarioId = {user.UsuarioId} AND BarbeiroId = {barber.BarbeiroId})", ct);
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM dbo.Agendamento WHERE UsuarioId = {user.UsuarioId} AND BarbeiroId = {barber.BarbeiroId}", ct);
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM dbo.PasswordResetCode WHERE UsuarioId = {user.UsuarioId}", ct);
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM dbo.Usuario WHERE UsuarioId = {user.UsuarioId}", ct);
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM dbo.Servico WHERE ServicoId = {service.ServicoId}", ct);
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM dbo.Barbeiro WHERE BarbeiroId = {barber.BarbeiroId}", ct);
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"DELETE FROM dbo.CategoriaServico WHERE CategoriaServicoId = {category.CategoriaServicoId}", ct);
            }
        }
    }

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

    private static SqlCommand CreateBookingCommand(
        SqlConnection connection,
        Usuario user,
        Barbeiro barber,
        Servico service,
        DateTime dateTime)
    {
        var command = new SqlCommand("dbo.sp_CriarAgendamento", connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.Add("@UsuarioId", SqlDbType.Int).Value = user.UsuarioId;
        command.Parameters.Add("@BarbeiroId", SqlDbType.Int).Value = barber.BarbeiroId;
        command.Parameters.Add("@ServicoId", SqlDbType.Int).Value = service.ServicoId;
        command.Parameters.Add("@DataHora", SqlDbType.DateTime2).Value = dateTime;
        command.Parameters.Add("@ValorTotal", SqlDbType.Decimal).Value = 45m;
        command.Parameters.Add("@NomeCliente", SqlDbType.VarChar, 150).Value = user.Nome;
        command.Parameters.Add("@TelefoneCliente", SqlDbType.VarChar, 20).Value = user.Telefone;
        return command;
    }

    private static async Task<DateTime> ReadBrasiliaNowAsync(SqlConnection connection, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(
                SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'E. South America Standard Time'
                AS DATETIME2
            )
            """;
        using var command = new SqlCommand(sql, connection);
        return (DateTime)(await command.ExecuteScalarAsync(ct))!;
    }

    private static async Task<int> CountTestBookingsAsync(
        SqlConnection connection,
        int userId,
        int barberId,
        CancellationToken ct)
    {
        using var command = new SqlCommand(
            "SELECT COUNT(*) FROM dbo.Agendamento WHERE UsuarioId = @UsuarioId AND BarbeiroId = @BarbeiroId",
            connection);
        command.Parameters.Add("@UsuarioId", SqlDbType.Int).Value = userId;
        command.Parameters.Add("@BarbeiroId", SqlDbType.Int).Value = barberId;
        return (int)(await command.ExecuteScalarAsync(ct))!;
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
                ["ConnectionStrings:RestrictedConnection"] = connection,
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
