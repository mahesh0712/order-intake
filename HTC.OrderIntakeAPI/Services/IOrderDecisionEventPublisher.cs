namespace HTC.OrderIntakeAPI.Services;

public interface IOrderDecisionEventPublisher
{
    Task PublishAsync(
        string payloadJson,
        CancellationToken cancellationToken);
}
