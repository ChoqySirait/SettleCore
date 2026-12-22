using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SettleCore.Application.Abstractions;
using SettleCore.Application.Reconciliation;
using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;
using SettleCore.Infrastructure.Ingestion;
using SettleCore.Infrastructure.Persistence;
using SettleCore.Infrastructure.Persistence.Interceptors;
using SettleCore.Infrastructure.Persistence.Repositories;
using SettleCore.Infrastructure.Persistence.Seeding;

namespace SettleCore.IntegrationTests.Persistence;

public sealed class EndToEndReconciliationPersistenceTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private DbContextOptions<SettleCoreDbContext> _options = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _options = new DbContextOptionsBuilder<SettleCoreDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new ImmutableLedgerInterceptor())
            .Options;

        await using var db = new SettleCoreDbContext(_options);
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task Sample_Dataset_Should_Reconcile_And_Persist_All_Strategies_With_Balanced_Ledger()
    {
        ChartOfAccountsMap accounts;
        await using (var seedDb = new SettleCoreDbContext(_options))
        {
            var seeder = new ChartOfAccountsSeeder(seedDb);
            accounts = await seeder.SeedDefaultIdrAccountsAsync();

            // Calling seeder a second time must be idempotent
            ChartOfAccountsMap secondSeed = await seeder.SeedDefaultIdrAccountsAsync();
            Assert.Equal(accounts, secondSeed);
            Assert.Equal(5, await seedDb.Accounts.CountAsync());
        }

        string rootPath = FindRepoRoot();
        string invoicesCsvPath = Path.Combine(rootPath, "samples", "invoices-sample.csv");
        string statementsCsvPath = Path.Combine(rootPath, "samples", "statements-sample.csv");

        var invoiceParser = new CsvInvoiceParser();
        var statementParser = new CsvStatementParser();

        ParseResult<InternalInvoice> parsedInvoices;
        ParseResult<ExternalStatementLine> parsedStatements;

        await using (FileStream invStream = File.OpenRead(invoicesCsvPath))
        {
            parsedInvoices = await invoiceParser.ParseAsync(invStream);
        }

        await using (FileStream stmtStream = File.OpenRead(statementsCsvPath))
        {
            parsedStatements = await statementParser.ParseAsync(stmtStream);
        }

        Assert.False(parsedInvoices.HasErrors);
        Assert.False(parsedStatements.HasErrors);
        Assert.Equal(19, parsedInvoices.ValidRecords.Count);
        Assert.Equal(19, parsedStatements.ValidRecords.Count);

        var runAtUtc = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

        await using (var workDb = new SettleCoreDbContext(_options))
        {
            var invoiceRepo = new InvoiceRepository(workDb);
            var statementRepo = new StatementRepository(workDb);
            var ledgerRepo = new LedgerRepository(workDb);
            var matchRepo = new ReconciliationMatchRepository(workDb);
            var unitOfWork = new EfUnitOfWork(workDb);

            foreach (InternalInvoice inv in parsedInvoices.ValidRecords)
            {
                await invoiceRepo.AddAsync(inv);
            }

            IReadOnlySet<Domain.ValueObjects.StatementFingerprint> knownFingerprints =
                await statementRepo.GetKnownFingerprintsAsync();

            var engine = new ReconciliationEngine();
            ReconciliationRunResult result = engine.Execute(new ReconciliationRunRequest(
                parsedInvoices.ValidRecords,
                parsedStatements.ValidRecords,
                knownFingerprints,
                accounts,
                runAtUtc));

            // Only persist non-duplicate statements (unique fingerprint constraint)
            HashSet<Domain.ValueObjects.StatementFingerprint> uniqueBatch = [];
            List<ExternalStatementLine> uniqueStatements = [];
            foreach (ExternalStatementLine stmt in parsedStatements.ValidRecords)
            {
                if (uniqueBatch.Add(stmt.Fingerprint))
                {
                    uniqueStatements.Add(stmt);
                }
            }

            await statementRepo.AddRangeAsync(uniqueStatements);
            foreach (JournalEntry journal in result.GeneratedJournalEntries)
            {
                await ledgerRepo.AddJournalEntryAsync(journal);
            }

            foreach (ReconciliationMatch match in result.Matches)
            {
                await matchRepo.AddAsync(match);
            }

            await unitOfWork.SaveChangesAsync();

            Assert.Equal(1, result.SkippedDuplicateStatementCount);
            Assert.Single(result.IgnoredStatements);
            Assert.Single(result.DisputedStatements);
            Assert.Equal(16, result.Matches.Count);
        }

        // Reload from a brand new DbContext instance
        await using (var verifyDb = new SettleCoreDbContext(_options))
        {
            List<ReconciliationMatch> matches = await verifyDb.ReconciliationMatches.ToListAsync();
            List<JournalEntry> journals = await verifyDb.JournalEntries.Include(j => j.Lines).ToListAsync();
            List<InternalInvoice> invoices = await verifyDb.InternalInvoices.ToListAsync();

            Assert.Equal(16, matches.Count);
            Assert.Contains(matches, m => m.Strategy == MatchStrategy.Exact);
            Assert.Contains(matches, m => m.Strategy == MatchStrategy.MdrTolerance);
            Assert.Contains(matches, m => m.Strategy == MatchStrategy.UniqueCodeVariance);
            Assert.Contains(matches, m => m.Strategy == MatchStrategy.BatchSettlement && m.InvoiceIds.Count == 4);
            Assert.Contains(matches, m => m.Strategy == MatchStrategy.PartialSettlement);

            Assert.Contains(invoices, i => i.Status == InvoiceStatus.PartiallySettled);
            Assert.Equal(16, journals.Count);

            decimal totalDebits = journals.Sum(j => j.TotalDebits.Amount);
            decimal totalCredits = journals.Sum(j => j.TotalCredits.Amount);
            Assert.Equal(totalDebits, totalCredits);
            Assert.True(totalDebits > 0m);
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SettleCore.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not locate SettleCore.sln.");
    }
}
