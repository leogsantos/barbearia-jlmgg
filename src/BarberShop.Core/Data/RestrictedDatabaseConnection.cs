using Microsoft.Extensions.Configuration;

namespace BarberShop.Data;

public static class RestrictedDatabaseConnection
{
    // Sem fallback para DefaultConnection: a aplicação nunca deve rodar com a conta administrativa.
    public static string GetRequired(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("RestrictedConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Configure ConnectionStrings:RestrictedConnection. DefaultConnection é reservada para migrations e seed.");
        return connectionString;
    }
}
