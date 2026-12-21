using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;

namespace SettleCore.Application.Reconciliation.Models;

public sealed record ReconciliationOptions
{
    public IReadOnlyDictionary<PaymentChannel, decimal> ChannelMdrRates { get; }
    public decimal MdrRoundingTolerance { get; }
    public decimal MaxUniqueCodeVariance { get; }
    public int MaxSettlementWindowDays { get; }
    public int BatchSettlementLookbackDays { get; }
    public IReadOnlySet<PaymentChannel> BatchEligibleChannels { get; }
    public IReadOnlySet<PaymentChannel> UniqueCodeEligibleChannels { get; }

    public static ReconciliationOptions Default { get; } = Create();

    private ReconciliationOptions(
        IReadOnlyDictionary<PaymentChannel, decimal> channelMdrRates,
        decimal mdrRoundingTolerance,
        decimal maxUniqueCodeVariance,
        int maxSettlementWindowDays,
        int batchSettlementLookbackDays,
        IReadOnlySet<PaymentChannel> batchEligibleChannels,
        IReadOnlySet<PaymentChannel> uniqueCodeEligibleChannels)
    {
        ChannelMdrRates = channelMdrRates;
        MdrRoundingTolerance = mdrRoundingTolerance;
        MaxUniqueCodeVariance = maxUniqueCodeVariance;
        MaxSettlementWindowDays = maxSettlementWindowDays;
        BatchSettlementLookbackDays = batchSettlementLookbackDays;
        BatchEligibleChannels = batchEligibleChannels;
        UniqueCodeEligibleChannels = uniqueCodeEligibleChannels;
    }

    public static ReconciliationOptions Create(
        IReadOnlyDictionary<PaymentChannel, decimal>? channelMdrRates = null,
        decimal mdrRoundingTolerance = 1.00m,
        decimal maxUniqueCodeVariance = 999.00m,
        int maxSettlementWindowDays = 3,
        int batchSettlementLookbackDays = 2,
        IReadOnlySet<PaymentChannel>? batchEligibleChannels = null,
        IReadOnlySet<PaymentChannel>? uniqueCodeEligibleChannels = null)
    {
        IReadOnlyDictionary<PaymentChannel, decimal> rates = channelMdrRates is null
            ? new Dictionary<PaymentChannel, decimal>
            {
                [PaymentChannel.Qris] = 0.007m,
                [PaymentChannel.BankTransfer] = 0m,
                [PaymentChannel.VirtualAccount] = 0m,
                [PaymentChannel.Cash] = 0m
            }.AsReadOnly()
            : new Dictionary<PaymentChannel, decimal>(channelMdrRates).AsReadOnly();

        foreach ((PaymentChannel channel, decimal rate) in rates)
        {
            if (rate < 0m || rate > 1m)
            {
                throw new InvalidDomainStateException(
                    $"MDR rate for channel '{channel}' must be between 0.0 and 1.0, but was {rate}.");
            }
        }

        if (mdrRoundingTolerance < 0m)
        {
            throw new InvalidDomainStateException("MdrRoundingTolerance cannot be negative.");
        }

        if (maxUniqueCodeVariance < 0m)
        {
            throw new InvalidDomainStateException("MaxUniqueCodeVariance cannot be negative.");
        }

        if (maxSettlementWindowDays < 0)
        {
            throw new InvalidDomainStateException("MaxSettlementWindowDays cannot be negative.");
        }

        if (batchSettlementLookbackDays < 0)
        {
            throw new InvalidDomainStateException("BatchSettlementLookbackDays cannot be negative.");
        }

        IReadOnlySet<PaymentChannel> batchChannels = batchEligibleChannels is null
            ? new HashSet<PaymentChannel> { PaymentChannel.Qris, PaymentChannel.VirtualAccount }
            : new HashSet<PaymentChannel>(batchEligibleChannels);

        IReadOnlySet<PaymentChannel> uniqueCodeChannels = uniqueCodeEligibleChannels is null
            ? new HashSet<PaymentChannel> { PaymentChannel.BankTransfer }
            : new HashSet<PaymentChannel>(uniqueCodeEligibleChannels);

        return new ReconciliationOptions(
            rates,
            mdrRoundingTolerance,
            maxUniqueCodeVariance,
            maxSettlementWindowDays,
            batchSettlementLookbackDays,
            batchChannels,
            uniqueCodeChannels);
    }

    public decimal GetMdrRate(PaymentChannel channel) =>
        ChannelMdrRates.TryGetValue(channel, out decimal rate) ? rate : 0m;
}
