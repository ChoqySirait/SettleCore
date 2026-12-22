using Microsoft.EntityFrameworkCore;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Infrastructure.Persistence;

public sealed class SettleCoreDbContext : DbContext
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalLine> JournalLines => Set<JournalLine>();
    public DbSet<InternalInvoice> InternalInvoices => Set<InternalInvoice>();
    public DbSet<ExternalStatementLine> ExternalStatementLines => Set<ExternalStatementLine>();
    public DbSet<ReconciliationMatch> ReconciliationMatches => Set<ReconciliationMatch>();

    public SettleCoreDbContext(DbContextOptions<SettleCoreDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SettleCoreDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
