using HTC.OrderIntakeAPI.Mappers;
using HTC.OrderIntakeAPI.Models.MiddleLayer;
using Microsoft.EntityFrameworkCore;

namespace HTC.OrderIntakeAPI.Services;

public sealed class CapacityQueryService(
    IDbContextFactory<AppDbContext> contextFactory,
    ICapacityConfigurationProvider configurationProvider,
    CapacityDecisionService decisionService,
    CapacityResponseMapper mapper) : ICapacityQueryService
{
    public async Task<CapacityResponse?> GetCapacityAsync(
        string storeId,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var store = configurationProvider.FindStore(storeId);
        if (store is null)
        {
            return null;
        }

        var capacity = decisionService.ResolveCapacity(store, date);
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var acceptedOrders = db.Orders.Where(order =>
            order.Accepted &&
            order.StoreId == store.StoreId &&
            order.ShipDate == date);
        var committedOrders = await acceptedOrders.LongCountAsync(cancellationToken);
        var committedItems = await acceptedOrders
            .SumAsync(order => (long?)order.ItemCount, cancellationToken) ?? 0;
        var carriers = store.Carriers
            .Select(configurationProvider.FindCarrier)
            .Where(carrier => carrier is not null)
            .Select(carrier => decisionService.BuildCarrierSchedule(store, date, carrier!))
            .ToArray();

        return mapper.Map(
            store,
            date,
            capacity,
            committedOrders,
            committedItems,
            carriers);
    }
}
