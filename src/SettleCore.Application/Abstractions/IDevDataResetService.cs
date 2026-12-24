namespace SettleCore.Application.Abstractions;

public interface IDevDataResetService
{
    Task ResetTransactionalDataAsync(CancellationToken cancellationToken = default);
}
