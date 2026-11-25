extern alias Api;

using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.RegularExpressions;
using BarberShop.Authentication;
using BarberShop.Data;
using BarberShop.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace BarberShop.Tests;

// Uma factory por teste: nenhum dado de desenvolvimento ou servidor externo é utilizado.
public sealed class ApiFactory : WebApplicationFactory<Api::Program>
{
    public const string JwtKey = "somente-testes-chave-aleatoria-suficientemente-longa-64-bytes-2026-abc";
    public const string JwtIssuer = "barbershop-tests";
    public const string JwtAudience = "barbershop-tests-client";

    public TestClock Clock { get; } = new(DateTimeOffset.UtcNow);
    public CapturingEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RestrictedConnection"] = "Server=localhost;Database=BarberShopTests;User Id=barber_app_user;Password=only-a-test-placeholder;",
                ["Jwt:Key"] = JwtKey,
                ["Jwt:Issuer"] = JwtIssuer,
                ["Jwt:Audience"] = JwtAudience,
                ["Jwt:ExpirationMinutes"] = "60"
            }));

        builder.ConfigureServices(services =>
        {
            // Também remove a configuração do provedor SQL Server registrada por AddDbContext.
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<DbConnection>();
            services.AddSingleton<DbConnection>(_ =>
            {
                var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
                connection.Open(); // O banco em memória existe enquanto esta conexão estiver aberta.
                return connection;
            });
            services.AddDbContext<AppDbContext>((provider, options) =>
                options.UseSqlite(provider.GetRequiredService<DbConnection>()));

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
        });
    }

    public async Task InitializeDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();

        var users = new[]
        {
            NewUser(TestData.AdminId, TestData.AdminEmail, "Admin", true),
            NewUser(TestData.ClientId, TestData.ClientEmail, "Cliente", true),
            NewUser(TestData.OtherClientId, TestData.OtherClientEmail, "Cliente", true),
            NewUser(TestData.InactiveClientId, TestData.InactiveClientEmail, "Cliente", false)
        };
        var hasher = new PasswordHasher<Usuario>();
        foreach (var user in users)
            user.Senha = hasher.HashPassword(user, TestData.Password);

        db.Usuarios.AddRange(users);
        db.CategoriaServicos.AddRange(
            new CategoriaServico { CategoriaServicoId = 1, Nome = "Corte", Ativo = true },
            new CategoriaServico { CategoriaServicoId = 2, Nome = "Categoria inativa", Ativo = false });
        db.Servicos.AddRange(
            new Servico { ServicoId = 1, CategoriaServicoId = 1, Nome = "Degradê", Preco = 45m, DuracaoMinutos = 45 },
            new Servico { ServicoId = 2, CategoriaServicoId = 1, Nome = "A consultar", Preco = null, DuracaoMinutos = 30 },
            new Servico { ServicoId = 3, CategoriaServicoId = 1, Nome = "Serviço inativo", Preco = 30m, DuracaoMinutos = 30, Ativo = false },
            new Servico { ServicoId = 4, CategoriaServicoId = 2, Nome = "Categoria indisponível", Preco = 50m, DuracaoMinutos = 60 });
        db.Barbeiros.AddRange(
            new Barbeiro { BarbeiroId = 1, Nome = "Barbeiro Um", Iniciais = "BU", Ativo = true },
            new Barbeiro { BarbeiroId = 2, Nome = "Barbeiro Dois", Iniciais = "BD", Ativo = true },
            new Barbeiro { BarbeiroId = 3, Nome = "Barbeiro Inativo", Iniciais = "BI", Ativo = false });
        await db.SaveChangesAsync();
    }

    public async Task<T> WithDatabaseAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Usuario NewUser(int id, string email, string role, bool active) => new()
    {
        UsuarioId = id,
        Nome = role == "Admin" ? "Administrador de teste" : $"Cliente {id}",
        Email = email,
        Telefone = "11999999999",
        TipoUsuario = role,
        Ativo = active,
        DataCadastro = Clock.GetUtcNow().UtcDateTime
    };
}

public static class TestData
{
    public const int AdminId = 1;
    public const int ClientId = 2;
    public const int OtherClientId = 3;
    public const int InactiveClientId = 4;
    public const string AdminEmail = "admin@tests.example";
    public const string ClientEmail = "cliente@tests.example";
    public const string OtherClientEmail = "outro@tests.example";
    public const string InactiveClientEmail = "inativo@tests.example";
    public const string Password = "SenhaDeTeste123!";
}

public sealed class TestClock(DateTimeOffset initialTime) : TimeProvider
{
    private DateTimeOffset _utcNow = initialTime;
    public override DateTimeOffset GetUtcNow() => _utcNow;
    public void Advance(TimeSpan duration) => _utcNow = _utcNow.Add(duration);
}

public sealed record CapturedEmail(string Recipient, string Subject, string Body);

public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<CapturedEmail> _messages = new();
    public IReadOnlyCollection<CapturedEmail> Messages => _messages.ToArray();

    public Task EnviarAsync(string destinatario, string assunto, string corpo, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _messages.Enqueue(new CapturedEmail(destinatario, assunto, corpo));
        return Task.CompletedTask;
    }

    public string LastCodeFor(string email)
    {
        var message = _messages.Last(item => item.Recipient == email);
        var match = Regex.Match(message.Body, @"Código:\s*(\d{6})", RegexOptions.CultureInvariant);
        if (!match.Success)
            throw new InvalidOperationException("O e-mail de recuperação não contém um código de seis dígitos.");
        return match.Groups[1].Value;
    }
}
