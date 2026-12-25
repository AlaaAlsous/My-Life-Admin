using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace My_Life_Admin.Data;

// PostgreSQL has its own migrations in Migrations/Postgres, next to the SQL Server ones.
public sealed class PostgresApplicationDbContext(DbContextOptions<PostgresApplicationDbContext> options)
    : ApplicationDbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Npgsql only accepts UTC values in its default column type. This keeps dates as they are in
        // SQL Server and SQLite: UTC, without a kind.
        configurationBuilder.Properties<DateTime>()
            .HaveConversion<UtcWithoutKindConverter>()
            .HaveColumnType("timestamp without time zone");
    }

    private sealed class UtcWithoutKindConverter() : ValueConverter<DateTime, DateTime>(
        value => DateTime.SpecifyKind(
            value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value,
            DateTimeKind.Unspecified),
        value => value);
}
