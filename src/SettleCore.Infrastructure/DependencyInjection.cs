using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SettleCore.Application.Abstractions;
using SettleCore.Application.Ledger;
using SettleCore.Application.Reconciliation;
using SettleCore.Infrastructure.Ingestion;
using SettleCore.Infrastructure.Persistence;
using SettleCore.Infrastructure.Persistence.Interceptors;
using SettleCore.Infrastructure.Persistence.Repositories;
using SettleCore.Infrastructure.Persistence.Seeding;

namespace SettleCore.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        string connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'ConnectionStrings:DefaultConnection' is not configured.");

        services.AddSingleton<ImmutableLedgerInterceptor>();

        services.AddDbContext<SettleCoreDbContext>((sp, options) =>
        {
            ImmutableLedgerInterceptor interceptor = sp.GetRequiredService<ImmutableLedgerInterceptor>();
            options.UseNpgsql(connectionString)
                .AddInterceptors(interceptor);
        });

        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
        services.AddScoped<IStatementRepository, StatementRepository>();
        services.AddScoped<ILedgerRepository, LedgerRepository>();
        services.AddScoped<IReconciliationMatchRepository, ReconciliationMatchRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<ChartOfAccountsSeeder>();
        services.AddScoped<IChartOfAccountsProvider>(sp => sp.GetRequiredService<ChartOfAccountsSeeder>());
        services.AddScoped<IDevDataResetService, DevDataResetService>();

        services.TryAddSingleton<ReconciliationJournalFactory>();
        services.TryAddSingleton<ReconciliationEngine>();
        services.TryAddSingleton<DisputeResolutionService>();

        services.AddSingleton<CsvStatementParser>();
        services.AddSingleton<JsonStatementParser>();
        services.AddSingleton<CsvInvoiceParser>();
        services.AddSingleton<JsonInvoiceParser>();
        services.AddSingleton<SyntheticDatasetGenerator>();

        services.AddSingleton<IStatementFileParser>(sp => sp.GetRequiredService<CsvStatementParser>());
        services.AddSingleton<IStatementFileParser>(sp => sp.GetRequiredService<JsonStatementParser>());
        services.AddSingleton<IInvoiceFileParser>(sp => sp.GetRequiredService<CsvInvoiceParser>());
        services.AddSingleton<IInvoiceFileParser>(sp => sp.GetRequiredService<JsonInvoiceParser>());
        services.AddSingleton<ISyntheticDatasetGenerator>(sp => sp.GetRequiredService<SyntheticDatasetGenerator>());

        return services;
    }
}
