using HTC.OrderIntakeAPI.Models.Core;
using HTC.OrderIntakeAPI.Models.MiddleLayer;

namespace HTC.OrderIntakeAPI.Services;

public interface IOrderIntakeProcessor
{
    Task<ProcessMessageResult> ProcessAsync(
        OrderMessage message,
        CancellationToken cancellationToken);
}
