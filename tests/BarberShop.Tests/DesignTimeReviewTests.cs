extern alias Api;

using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace BarberShop.Tests;

public sealed class DesignTimeReviewTests
{
    [Fact]
    public void Ef_tooling_accepts_explicit_connection_override_without_opening_a_database()
    {
        const string connection = "Server=localhost,1;Database=ExplicitDesignTime;Integrated Security=true;Connect Timeout=1";
        var factory = new Api::BarberShop.Api.Data.AppDbContextFactory();
        using var db = factory.CreateDbContext([$"--ConnectionStrings:DefaultConnection={connection}"]);
        // O SqlClient normaliza aliases como Server/Data Source. O que precisa
        // continuar igual são os parâmetros, não a grafia da connection string.
        var actual = new SqlConnectionStringBuilder(db.Database.GetConnectionString());
        Assert.Equal("localhost,1", actual.DataSource);
        Assert.Equal("ExplicitDesignTime", actual.InitialCatalog);
        Assert.True(actual.IntegratedSecurity);
        Assert.Equal(1, actual.ConnectTimeout);
        Assert.Equal(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
    }
}
