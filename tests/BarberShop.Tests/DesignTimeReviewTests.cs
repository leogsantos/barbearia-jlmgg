using BarberShop.Data;
using Microsoft.EntityFrameworkCore;

namespace BarberShop.Tests;

public sealed class DesignTimeReviewTests
{
    [Fact]
    public void Ef_tooling_creates_sql_server_context_without_starting_the_application()
    {
        var factory = new AppDbContextFactory();
        using var db = factory.CreateDbContext([]);
        Assert.True(db.Database.IsSqlServer());
        Assert.False(string.IsNullOrWhiteSpace(db.Database.GetConnectionString()));
        Assert.Equal(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
    }
}
