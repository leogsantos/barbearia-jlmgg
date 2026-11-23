using System.Data.Common;
using System.Net;
using System.Net.Sockets;
using System.Text;
using BarberShop.Authentication;
using BarberShop.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;

namespace BarberShop.Tests;

public sealed class InfrastructureTests
{
    [Fact]
    public void SqlServer_model_matches_latest_migration_without_connecting()
    {
        using var db = CreateModelOnlyContext();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Contains("20261022051322_RecuperacaoSenha", db.Database.GetMigrations());
        Assert.Equal(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
    }

    [Fact]
    public void Restricted_connection_is_required_and_never_falls_back_to_admin_connection()
    {
        var missing = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=Tests;User Id=sa;Password=admin;"
        }).Build();

        Assert.Throws<InvalidOperationException>(() => RestrictedDatabaseConnection.GetRequired(missing));

        var wrongLogin = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:RestrictedConnection"] = "Server=localhost;Database=Tests;User Id=sa;Password=admin;"
        }).Build();
        Assert.Throws<InvalidOperationException>(() => RestrictedDatabaseConnection.GetRequired(wrongLogin));

        var restricted = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:RestrictedConnection"] = "Server=localhost;Database=Tests;User Id=barber_app_user;Password=test;"
        }).Build();
        Assert.Contains("User Id=barber_app_user", RestrictedDatabaseConnection.GetRequired(restricted));
    }

    [Fact]
    public void SqlServer_scripts_include_recovery_constraints_and_idempotent_migration_guards()
    {
        using var db = CreateModelOnlyContext();
        var create = db.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE [PasswordResetCode]", create);
        Assert.Contains("[CodigoHash] nvarchar(255) NOT NULL", create);
        Assert.Contains("CREATE UNIQUE INDEX [IX_Usuario_Email]", create);
        Assert.Contains("CREATE UNIQUE INDEX [IX_PasswordResetCode_UsuarioId]", create);
        Assert.Contains("WHERE [UtilizadoEmUtc] IS NULL", create);
        Assert.Contains("FK_PasswordResetCode_Usuario_UsuarioId", create);

        var migrations = db.GetService<IMigrator>().GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);
        Assert.Contains("IF NOT EXISTS", migrations);
        Assert.Contains("[__EFMigrationsHistory]", migrations);
        Assert.Contains("20261022051322_RecuperacaoSenha", migrations);
        Assert.Contains("BEGIN TRANSACTION", migrations);
        Assert.Contains("COMMIT", migrations);
        Assert.Equal(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
    }

    [Fact]
    public async Task Smtp_sender_delivers_real_message_to_loopback_capture_only()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var captured = CaptureSmtpAsync(listener, timeout.Token);
            var sender = new SmtpEmailSender(Options.Create(new SmtpOptions
            {
                Host = IPAddress.Loopback.ToString(),
                Porta = ((IPEndPoint)listener.LocalEndpoint).Port,
                Remetente = "nao-responda@tests.example",
                HabilitarSsl = false
            }));
            await sender.EnviarAsync("destino@tests.example", "Recuperacao de senha", "Codigo de teste: 123456", timeout.Token);
            var message = await captured;
            Assert.Contains("MAIL FROM:<nao-responda@tests.example>", message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("RCPT TO:<destino@tests.example>", message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Subject: Recuperacao de senha", message);
            Assert.Contains("Codigo de teste: 123456", message);
            Assert.DoesNotContain("AUTH ", message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            timeout.Cancel();
            listener.Stop();
        }
    }

    private static AppDbContext CreateModelOnlyContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer("Server=localhost,1;Database=ModelOnlyTests;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=1")
        .AddInterceptors(new RejectDatabaseConnection()).Options);

    private sealed class RejectDatabaseConnection : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
            throw new InvalidOperationException("O teste de modelo não pode abrir conexão com banco.");

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("O teste de modelo não pode abrir conexão com banco.");
    }

    private static async Task<string> CaptureSmtpAsync(TcpListener listener, CancellationToken ct)
    {
        using var client = await listener.AcceptTcpClientAsync(ct);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
        await using var writer = new StreamWriter(stream, Encoding.ASCII, 1024, leaveOpen: true)
        {
            AutoFlush = true, NewLine = "\r\n"
        };
        var captured = new StringBuilder();
        var receivingBody = false;
        await writer.WriteLineAsync("220 localhost ESMTP test capture");
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (receivingBody)
            {
                if (line == ".")
                {
                    receivingBody = false;
                    await writer.WriteLineAsync("250 Message accepted");
                }
                else captured.AppendLine(line);
                continue;
            }
            captured.AppendLine(line);
            if (line.StartsWith("DATA", StringComparison.OrdinalIgnoreCase))
            {
                receivingBody = true;
                await writer.WriteLineAsync("354 End data with <CRLF>.<CRLF>");
            }
            else if (line.StartsWith("QUIT", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("221 Bye");
                break;
            }
            else await writer.WriteLineAsync("250 localhost");
        }
        return captured.ToString();
    }
}
