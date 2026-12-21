namespace SettleCore.Domain.Common.Enums;

public enum MatchStrategy
{
    Exact = 1,
    MdrTolerance = 2,
    UniqueCodeVariance = 3,
    BatchSettlement = 4,
    ManualResolution = 5,
    PartialSettlement = 6
}
