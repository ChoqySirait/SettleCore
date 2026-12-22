namespace SettleCore.Application.Abstractions;

public sealed record RowParseError(
    int LineNumber,
    string Field,
    string RawValue,
    string ErrorMessage);

public sealed record ParseResult<T>(
    IReadOnlyList<T> ValidRecords,
    IReadOnlyList<RowParseError> Errors)
{
    public bool HasErrors => Errors.Count > 0;
}
