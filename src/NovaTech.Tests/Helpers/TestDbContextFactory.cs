using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Tests.Helpers;

public static class TestDbContextFactory
{
    public static ApplicationDbContext Create()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection, contextOwnsConnection: true)
            .Options;

        var context = new SqliteTestDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    public static ApplicationDbContext CreateSqlServerModelOnly()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(@"Server=(localdb)\unused;Database=ModelOnly;Trusted_Connection=True")
            .Options;

        return new ApplicationDbContext(options);
    }
}
