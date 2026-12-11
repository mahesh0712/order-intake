namespace HTC.OrderIntakeAPI.Services;

public interface IOutboxDispatcher
{
    Task DispatchPendingAsync(CancellationToken cancellationToken);
}
