using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TheRipplers.Api.Infrastructure;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<RipplersDbContext>
{
    public RipplersDbContext CreateDbContext(string[] args)
    {
        // Migration generation requires no credentials; application requires real configuration.
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres");
        return new RipplersDbContext(new DbContextOptionsBuilder<RipplersDbContext>().UseNpgsql(connection ?? "", postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "ripplers")).Options);
    }
}
