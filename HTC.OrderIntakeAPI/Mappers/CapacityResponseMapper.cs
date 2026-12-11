using HTC.OrderIntakeAPI.Models.Core;
using HTC.OrderIntakeAPI.Models.MiddleLayer;

namespace HTC.OrderIntakeAPI.Mappers;

public sealed class CapacityResponseMapper
{
    public CapacityResponse Map(
        StoreDefinition store,
        DateOnly date,
        CapacityResolution capacity,
        long committedOrders,
        long committedItems,
        IReadOnlyList<CarrierSchedule> carriers) =>
        new(
            store.StoreId,
            date,
            store.TimeZone,
            capacity.Source,
            capacity.Reason,
            capacity.MaxOrders,
            capacity.MaxItems,
            committedOrders,
            committedItems,
            Math.Max(0, capacity.MaxOrders - (int)Math.Min(int.MaxValue, committedOrders)),
            Math.Max(0, (long)capacity.MaxItems - committedItems),
            carriers.Select(carrier => new CarrierTimeResponse(
                carrier.CarrierCode,
                carrier.CutoffLocal,
                carrier.CutoffUtc,
                carrier.StagingDeadlineLocal,
                carrier.StagingDeadlineUtc)).ToArray());
}
