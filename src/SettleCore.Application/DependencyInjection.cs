using Microsoft.Extensions.DependencyInjection;
using SettleCore.Application.Ledger;
using SettleCore.Application.Reconciliation;
using SettleCore.Application.UseCases;

namespace SettleCore.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<ReconciliationJournalFactory>();
        services.AddSingleton<ReconciliationEngine>();
        services.AddSingleton<DisputeResolutionService>();

        services.AddScoped<IngestionOrchestrator>();
        services.AddScoped<ReconciliationOrchestrator>();
        services.AddScoped<LedgerQueryService>();

        return services;
    }
}
