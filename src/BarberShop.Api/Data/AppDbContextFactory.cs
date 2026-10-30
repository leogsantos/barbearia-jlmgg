using BarberShop.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BarberShop.Api.Data;

// O comando dotnet ef precisa criar o contexto sem subir a API inteira.
// Assim é possível gerar e revisar uma migration sem exigir JWT, SMTP ou conexão aberta.
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        // appsettings.json é copiado para a saída da API durante o build. Usar essa
        // configuração mantém dotnet ef e dotnet run apontando para a mesma instância.
        // A variável de ambiente continua tendo prioridade, como na execução normal.
        var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var assemblyDirectory = Path.GetDirectoryName(typeof(AppDbContextFactory).Assembly.Location)!;
        var configuration = new ConfigurationBuilder()
            .SetBasePath(assemblyDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();
        var connection = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Configure ConnectionStrings__DefaultConnection para usar o Entity Framework.");
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options);
    }
}
