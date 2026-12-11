namespace HTC.OrderIntakeAPI.Models.Core;

public sealed class CapacityConfiguration
{
    public List<StoreDefinition> Stores { get; init; } = [];
    public List<CarrierDefinition> Carriers { get; init; } = [];
}

public sealed class StoreDefinition
{
    public string StoreId { get; init; } = "";
    public string TimeZone { get; init; } = "";
    public List<string> Carriers { get; init; } = [];
    public List<BaseSchedule> BaseSchedules { get; init; } = [];
    public List<CapacityOverride> Overrides { get; init; } = [];
    public List<StoreShutOff> ShutOffs { get; init; } = [];
}

public sealed class BaseSchedule
{
    public DateOnly EffectiveFrom { get; init; }
    public Dictionary<DayOfWeek, CapacityLimit> Days { get; init; } = [];
}

public sealed class CapacityOverride
{
    public DateOnly Date { get; init; }
    public int MaxOrders { get; init; }
    public int MaxItems { get; init; }
    public string Reason { get; init; } = "";
}

public sealed class StoreShutOff
{
    public DateOnly Date { get; init; }
    public string Reason { get; init; } = "";
}

public sealed class CapacityLimit
{
    public int MaxOrders { get; init; }
    public int MaxItems { get; init; }
}

public sealed class CarrierDefinition
{
    public string CarrierCode { get; init; } = "";
    public PickupWindow PickupWindow { get; init; } = new();
    public int FulfillmentBufferMinutes { get; init; }
    public int StagingBufferMinutes { get; init; }
    public List<DateOnly> BlackoutDates { get; init; } = [];
}

public sealed class PickupWindow
{
    public TimeOnly Start { get; init; }
    public TimeOnly End { get; init; }
}

public sealed class OrderMessage
{
    public string MessageId { get; init; } = "";
    public string Type { get; init; } = "";
    public string OrderId { get; init; } = "";
    public int Version { get; init; }
    public DateTimeOffset SentAt { get; init; }
    public OrderPayload Payload { get; init; } = new();
}

public sealed class OrderPayload
{
    public string StoreId { get; init; } = "";
    public string Carrier { get; init; } = "";
    public DateOnly ShipDate { get; init; }
    public List<OrderItem> Items { get; init; } = [];
}

public sealed class OrderItem
{
    public string Sku { get; init; } = "";
    public int Qty { get; init; }
}

public sealed record CapacityResolution(
    int MaxOrders,
    int MaxItems,
    string Source,
    string? Reason);

public sealed record CarrierSchedule(
    string CarrierCode,
    DateTimeOffset CutoffLocal,
    DateTimeOffset CutoffUtc,
    DateTimeOffset StagingDeadlineLocal,
    DateTimeOffset StagingDeadlineUtc);

public sealed record DecisionEvaluation(
    bool Accepted,
    IReadOnlyList<string> ReasonCodes,
    CapacityResolution Capacity,
    CarrierSchedule? CarrierSchedule,
    long OrderItemCount);
