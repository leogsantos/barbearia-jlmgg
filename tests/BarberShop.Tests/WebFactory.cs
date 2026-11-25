extern alias Web;

using System.Data.Common;
using BarberShop.Authentication;
using BarberShop.Data;
using BarberShop.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;

namespace BarberShop.Tests;

public sealed class WebFactory : WebApplicationFactory<Web::Program>
{
    public TestClock Clock { get; } = new(DateTimeOffset.UtcNow);
    public CapturingEmailSender Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:RestrictedConnection"] = "Server=localhost;Database=BarberShopTests;User Id=barber_app_user;Password=only-a-test-placeholder;"
            }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<DbConnection>();
            services.AddSingleton<DbConnection>(_ =>
            {
                var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
                connection.Open();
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

    public HttpClient CreateBrowser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    public async Task InitializeDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();
        var hasher = new PasswordHasher<Usuario>();
        foreach (var (id, email, role) in new[]
        {
            (TestData.AdminId, TestData.AdminEmail, "Admin"),
            (TestData.ClientId, TestData.ClientEmail, "Cliente"),
            (TestData.OtherClientId, TestData.OtherClientEmail, "Cliente")
        })
        {
            var usuario = new Usuario
            {
                UsuarioId = id, Nome = $"Usuário web {id}", Email = email,
                Telefone = "11999999999", TipoUsuario = role, Ativo = true,
                DataCadastro = Clock.GetUtcNow().UtcDateTime
            };
            usuario.Senha = hasher.HashPassword(usuario, TestData.Password);
            db.Usuarios.Add(usuario);
        }
        db.CategoriaServicos.Add(new CategoriaServico { CategoriaServicoId = 1, Nome = "Cortes", Ativo = true });
        db.Servicos.Add(new Servico
        {
            ServicoId = 1, CategoriaServicoId = 1, Nome = "Corte web", Preco = 40m, DuracaoMinutos = 30, Ativo = true
        });
        db.Barbeiros.Add(new Barbeiro { BarbeiroId = 1, Nome = "Barbeiro web", Iniciais = "BW", Ativo = true });
        await db.SaveChangesAsync();
    }

    public async Task<T> WithDatabaseAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
