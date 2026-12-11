using HTC.OrderIntakeAPI.Models.Core;

namespace HTC.OrderIntakeAPI.Services;

public interface IOrderMessageSource
{
    Task<IReadOnlyList<OrderMessage>> ReadMessagesAsync(CancellationToken cancellationToken);
}
