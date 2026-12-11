namespace HTC.OrderIntakeAPI.Models.Core;

public sealed class OrderEntity
{
    public string OrderId { get; set; } = "";
    public int Version { get; set; }
    public string StoreId { get; set; } = "";
    public string CarrierCode { get; set; } = "";
    public DateOnly ShipDate { get; set; }
    public long ItemCount { get; set; }
    public bool Accepted { get; set; }
    public string ReasonCodesJson { get; set; } = "[]";
    public string LastMessageId { get; set; } = "";
    public DateTimeOffset SentAtUtc { get; set; }
}

public sealed class ProcessedMessageEntity
{
    public string MessageId { get; set; } = "";
    public string OrderId { get; set; } = "";
    public int Version { get; set; }
    public string Status { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTimeOffset ProcessedAtUtc { get; set; }
}

public sealed class DecisionOutboxEntity
{
    public string MessageId { get; set; } = "";
    public string OrderId { get; set; } = "";
    public string EventType { get; set; } = "";
    public string PayloadJson { get; set; } = "";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
}

public sealed class ProcessingErrorEntity
{
    public string MessageId { get; set; } = "";
    public string OrderId { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTimeOffset OccurredAtUtc { get; set; }
}
