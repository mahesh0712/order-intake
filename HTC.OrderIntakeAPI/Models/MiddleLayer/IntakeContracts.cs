namespace HTC.OrderIntakeAPI.Models.MiddleLayer;

public sealed record ProcessMessageResult(
    string MessageId,
    string OrderId,
    string Status,
    IReadOnlyList<string> ReasonCodes,
    string? Detail = null);

public sealed record CapacityResponse(
    string StoreId,
    DateOnly Date,
    string TimeZone,
    string CapacitySource,
    string? CapacityReason,
    int MaxOrders,
    int MaxItems,
    long CommittedOrders,
    long CommittedItems,
    int RemainingOrders,
    long RemainingItems,
    IReadOnlyList<CarrierTimeResponse> Carriers);

public sealed record CarrierTimeResponse(
    string CarrierCode,
    DateTimeOffset CutoffLocal,
    DateTimeOffset CutoffUtc,
    DateTimeOffset StagingDeadlineLocal,
    DateTimeOffset StagingDeadlineUtc);

public sealed record OrderDecisionEvent(
    string EventId,
    string EventType,
    string MessageId,
    string OrderId,
    int Version,
    string StoreId,
    string CarrierCode,
    DateOnly ShipDate,
    long ItemCount,
    DateTimeOffset OccurredAtUtc,
    IReadOnlyList<string> ReasonCodes);
