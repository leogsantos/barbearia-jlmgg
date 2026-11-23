using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace BarberShop.Data;

public static class RestrictedDatabaseConnection
{
    public static string GetRequired(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("RestrictedConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Configure ConnectionStrings:RestrictedConnection com o login barber_app_user. DefaultConnection e reservado para migrations e seed.");

        var parsed = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(parsed.UserID, "barber_app_user", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "ConnectionStrings:RestrictedConnection deve usar o login barber_app_user.");

        return connectionString;
    }
}
