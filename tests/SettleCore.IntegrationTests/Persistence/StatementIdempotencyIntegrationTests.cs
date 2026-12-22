using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;
using SettleCore.Infrastructure.Persistence;
using SettleCore.Infrastructure.Persistence.Interceptors;

namespace SettleCore.IntegrationTests.Persistence;

public sealed class StatementIdempotencyIntegrationTests : IAsyncLifetime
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
    public async Task Inserting_Duplicate_StatementFingerprint_Should_Throw_DbUpdateException()
    {
        var first = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "TRF-UNIQUE-001",
            new DateOnly(2026, 12, 20),
            Money.Of(250_000m, "IDR"),
            StatementDirection.Inflow);

        await using (var db = new SettleCoreDbContext(_options))
        {
            db.ExternalStatementLines.Add(first);
            await db.SaveChangesAsync();
        }

        var duplicateNormalized = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "  trf-unique-001  ",
            new DateOnly(2026, 12, 20),
            Money.Of(250_000m, "IDR"),
            StatementDirection.Inflow);

        Assert.Equal(first.Fingerprint, duplicateNormalized.Fingerprint);

        await using (var db = new SettleCoreDbContext(_options))
        {
            db.ExternalStatementLines.Add(duplicateNormalized);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }
}
