using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.ValueObjects;
using SettleCore.Infrastructure.Persistence;
using SettleCore.Infrastructure.Persistence.Interceptors;

namespace SettleCore.IntegrationTests.Persistence;

public sealed class LedgerImmutabilityIntegrationTests : IAsyncLifetime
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
    public async Task Posted_JournalEntry_And_Lines_Should_Persist_And_Block_Update_And_Delete()
    {
        Account cash = Account.Create("1010", "Cash", AccountType.Asset, "IDR");
        Account mdr = Account.Create("5100", "MDR Expense", AccountType.Expense, "IDR");
        Account ar = Account.Create("1100", "AR", AccountType.Asset, "IDR");

        var now = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        JournalEntry entry = JournalEntry.Post(
            "STL-IMMUT-001",
            "QRIS MDR settlement",
            now,
            [
                JournalLine.Debit(cash.Id, Money.Of(99_300m, "IDR"), "Net payout"),
                JournalLine.Debit(mdr.Id, Money.Of(700m, "IDR"), "0.7% MDR"),
                JournalLine.Credit(ar.Id, Money.Of(100_000m, "IDR"), "Clear AR")
            ]);

        await using (var db = new SettleCoreDbContext(_options))
        {
            db.Accounts.AddRange(cash, mdr, ar);
            db.JournalEntries.Add(entry);
            await db.SaveChangesAsync();
        }

        await using (var verifyDb = new SettleCoreDbContext(_options))
        {
            JournalEntry? loaded = await verifyDb.JournalEntries
                .Include(j => j.Lines)
                .FirstOrDefaultAsync(j => j.Id == entry.Id);

            Assert.NotNull(loaded);
            Assert.Equal(3, loaded.Lines.Count);
            Assert.Equal(Money.Of(100_000m, "IDR"), loaded.TotalDebits);
            Assert.Equal(Money.Of(100_000m, "IDR"), loaded.TotalCredits);

            // Attempt to modify JournalEntry
            verifyDb.Entry(loaded).Property(j => j.Description).CurrentValue = "Tampered description";
            verifyDb.Entry(loaded).State = EntityState.Modified;

            InvalidOperationException updateEx = await Assert.ThrowsAsync<InvalidOperationException>(
                () => verifyDb.SaveChangesAsync());
            Assert.Contains("Ledger immutability violation", updateEx.Message);
        }

        await using (var deleteDb = new SettleCoreDbContext(_options))
        {
            JournalEntry loaded = await deleteDb.JournalEntries
                .Include(j => j.Lines)
                .FirstAsync(j => j.Id == entry.Id);

            // Attempt to delete a JournalLine
            deleteDb.JournalLines.Remove(loaded.Lines[0]);

            InvalidOperationException deleteEx = await Assert.ThrowsAsync<InvalidOperationException>(
                () => deleteDb.SaveChangesAsync());
            Assert.Contains("Ledger immutability violation", deleteEx.Message);
        }

        // Persist reversal entry cleanly
        JournalEntry reversal = entry.CreateReversal("REV-STL-IMMUT-001", "Audit reversal test", now.AddHours(1));
        await using (var revDb = new SettleCoreDbContext(_options))
        {
            revDb.JournalEntries.Add(reversal);
            await revDb.SaveChangesAsync();
        }

        await using (var finalDb = new SettleCoreDbContext(_options))
        {
            JournalEntry? loadedReversal = await finalDb.JournalEntries
                .Include(j => j.Lines)
                .FirstOrDefaultAsync(j => j.Id == reversal.Id);

            Assert.NotNull(loadedReversal);
            Assert.True(loadedReversal.IsReversal);
            Assert.Equal(entry.Id, loadedReversal.ReversesEntryId);
            Assert.Equal(Money.Of(100_000m, "IDR"), loadedReversal.TotalDebits);
        }
    }
}
