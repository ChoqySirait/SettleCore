using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SettleCore.Infrastructure.Persistence;
using SettleCore.Infrastructure.Persistence.Interceptors;
using SettleCore.Infrastructure.Persistence.Seeding;

namespace SettleCore.IntegrationTests.Api;

public sealed class SettleCoreWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=settlecore_test");
        builder.UseSetting("Database:InitializeOnStartup", "false");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<SettleCoreDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<SettleCoreDbContext>>();

            services.AddDbContext<SettleCoreDbContext>((sp, options) =>
            {
                ImmutableLedgerInterceptor interceptor = sp.GetRequiredService<ImmutableLedgerInterceptor>();
                options.UseSqlite(_connection)
                    .AddInterceptors(interceptor);
            });
        });
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();

        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        SettleCoreDbContext db = scope.ServiceProvider.GetRequiredService<SettleCoreDbContext>();
        await db.Database.EnsureCreatedAsync();

        ChartOfAccountsSeeder seeder = scope.ServiceProvider.GetRequiredService<ChartOfAccountsSeeder>();
        await seeder.SeedDefaultIdrAccountsAsync();
    }

    public new async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
        await base.DisposeAsync();
    }
}
