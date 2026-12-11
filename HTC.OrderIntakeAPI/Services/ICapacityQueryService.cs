using HTC.OrderIntakeAPI.Models.MiddleLayer;

namespace HTC.OrderIntakeAPI.Services;

public interface ICapacityQueryService
{
    Task<CapacityResponse?> GetCapacityAsync(
        string storeId,
        DateOnly date,
        CancellationToken cancellationToken);
}
