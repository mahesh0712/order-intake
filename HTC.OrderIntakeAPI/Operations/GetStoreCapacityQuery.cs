using HTC.OrderIntakeAPI.Models.MiddleLayer;
using HTC.OrderIntakeAPI.Services;
using MediatR;

namespace HTC.OrderIntakeAPI.Operations;

public sealed record GetStoreCapacityQuery(string StoreId, DateOnly Date)
    : IRequest<CapacityResponse?>;

public sealed class GetStoreCapacityHandler(ICapacityQueryService queryService)
    : IRequestHandler<GetStoreCapacityQuery, CapacityResponse?>
{
    public Task<CapacityResponse?> Handle(
        GetStoreCapacityQuery request,
        CancellationToken cancellationToken) =>
        queryService.GetCapacityAsync(request.StoreId, request.Date, cancellationToken);
}
