using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SettleCore.Infrastructure.Persistence;

public sealed class SettleCoreDbContextFactory : IDesignTimeDbContextFactory<SettleCoreDbContext>
{
    public SettleCoreDbContext CreateDbContext(string[] args)
    {
        string connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=settlecore;Username=settlecore;Password=settlecore_dev_password";

        var optionsBuilder = new DbContextOptionsBuilder<SettleCoreDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new SettleCoreDbContext(optionsBuilder.Options);
    }
}
