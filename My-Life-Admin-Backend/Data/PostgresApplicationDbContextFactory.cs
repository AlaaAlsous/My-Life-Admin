using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace My_Life_Admin.Data;

public sealed class PostgresApplicationDbContextFactory : IDesignTimeDbContextFactory<PostgresApplicationDbContext>
{
    public PostgresApplicationDbContext CreateDbContext(string[] args)
    {
        // Adding a migration never connects, so the address does not have to exist.
        var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? "postgres://postgres@localhost:5432/mylife";

        var options = new DbContextOptionsBuilder<PostgresApplicationDbContext>()
            .UseNpgsql(PostgresConnection.FromUrl(databaseUrl))
            .Options;

        return new PostgresApplicationDbContext(options);
    }
}
