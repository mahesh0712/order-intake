using System.Data;
using System.Text.Json;
using HTC.OrderIntakeAPI.Models.Core;
using HTC.OrderIntakeAPI.Models.MiddleLayer;
using Microsoft.EntityFrameworkCore;

namespace HTC.OrderIntakeAPI.Services;

public sealed class OrderIntakeProcessor(
    IDbContextFactory<AppDbContext> contextFactory,
    ICapacityConfigurationProvider configurationProvider,
    CapacityDecisionService decisionService,
    StripedLockProvider lockProvider) : IOrderIntakeProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ProcessMessageResult> ProcessAsync(
        OrderMessage message,
        CancellationToken cancellationToken)
    {
        var validationErrors = Validate(message);
        if (validationErrors.Count > 0)
        {
            if (string.IsNullOrWhiteSpace(message.MessageId))
            {
                return await RecordProcessingErrorAsync(message, string.Join("; ", validationErrors), cancellationToken);
            }

            await using var messageLock = await lockProvider.AcquireAsync(
                cancellationToken,
                $"message:{message.MessageId}");
            return await RecordProcessingErrorAsync(
                message,
                string.Join("; ", validationErrors),
                cancellationToken);
        }

        var store = configurationProvider.FindStore(message.Payload.StoreId)!;
        await using var entityLocks = await lockProvider.AcquireAsync(
            cancellationToken,
            $"message:{message.MessageId}",
            $"order:{message.OrderId}");
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var existingMessage = await db.ProcessedMessages
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.MessageId == message.MessageId, cancellationToken);
        if (existingMessage is not null)
        {
            return DuplicateResult(message, existingMessage);
        }

        var existingOrder = await db.Orders
            .SingleOrDefaultAsync(order => order.OrderId == message.OrderId, cancellationToken);
        var capacityKeys = new List<string>
        {
            $"capacity:{store.StoreId}:{message.Payload.ShipDate:yyyy-MM-dd}"
        };
        if (existingOrder is { Accepted: true })
        {
            capacityKeys.Add($"capacity:{existingOrder.StoreId}:{existingOrder.ShipDate:yyyy-MM-dd}");
        }

        await using var capacityLocks = await lockProvider.AcquireAsync(
            cancellationToken,
            capacityKeys.ToArray());
        await using var persistenceLock = await lockProvider.AcquirePersistenceWriteLockAsync(
            db.Database.ProviderName,
            cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        if (existingOrder is not null && message.Version <= existingOrder.Version)
        {
            var staleMessage = new ProcessedMessageEntity
            {
                MessageId = message.MessageId,
                OrderId = message.OrderId,
                Version = message.Version,
                Status = "StaleVersion",
                Detail = $"Order version {existingOrder.Version} is already current.",
                ProcessedAtUtc = DateTimeOffset.UtcNow
            };
            db.ProcessedMessages.Add(staleMessage);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ProcessMessageResult(
                message.MessageId,
                message.OrderId,
                staleMessage.Status,
                [],
                staleMessage.Detail);
        }

        var committedOrders = await db.Orders
            .Where(order =>
                order.Accepted &&
                order.StoreId == store.StoreId &&
                order.ShipDate == message.Payload.ShipDate &&
                order.OrderId != message.OrderId)
            .LongCountAsync(cancellationToken);
        var committedItems = await db.Orders
            .Where(order =>
                order.Accepted &&
                order.StoreId == store.StoreId &&
                order.ShipDate == message.Payload.ShipDate &&
                order.OrderId != message.OrderId)
            .SumAsync(order => (long?)order.ItemCount, cancellationToken) ?? 0;

        var evaluation = decisionService.Evaluate(
            message,
            store,
            committedOrders,
            committedItems);
        var reasonsJson = JsonSerializer.Serialize(evaluation.ReasonCodes, JsonOptions);
        var status = evaluation.Accepted ? "Accepted" : "Rejected";
        var order = existingOrder ?? new OrderEntity { OrderId = message.OrderId };
        order.Version = message.Version;
        order.StoreId = store.StoreId;
        order.CarrierCode = message.Payload.Carrier;
        order.ShipDate = message.Payload.ShipDate;
        order.ItemCount = evaluation.OrderItemCount;
        order.Accepted = evaluation.Accepted;
        order.ReasonCodesJson = reasonsJson;
        order.LastMessageId = message.MessageId;
        order.SentAtUtc = message.SentAt.ToUniversalTime();

        if (existingOrder is null)
        {
            db.Orders.Add(order);
        }

        var processedMessage = new ProcessedMessageEntity
        {
            MessageId = message.MessageId,
            OrderId = message.OrderId,
            Version = message.Version,
            Status = status,
            Detail = reasonsJson,
            ProcessedAtUtc = DateTimeOffset.UtcNow
        };
        var decisionEvent = new OrderDecisionEvent(
            message.MessageId,
            evaluation.Accepted ? "OrderAccepted" : "OrderRejected",
            message.MessageId,
            message.OrderId,
            message.Version,
            store.StoreId,
            message.Payload.Carrier,
            message.Payload.ShipDate,
            evaluation.OrderItemCount,
            DateTimeOffset.UtcNow,
            evaluation.ReasonCodes);

        db.ProcessedMessages.Add(processedMessage);
        db.DecisionOutbox.Add(new DecisionOutboxEntity
        {
            MessageId = message.MessageId,
            OrderId = message.OrderId,
            EventType = decisionEvent.EventType,
            PayloadJson = JsonSerializer.Serialize(decisionEvent, JsonOptions),
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ProcessMessageResult(
            message.MessageId,
            message.OrderId,
            status,
            evaluation.ReasonCodes);
    }

    private async Task<ProcessMessageResult> RecordProcessingErrorAsync(
        OrderMessage message,
        string detail,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(message.MessageId))
        {
            return new ProcessMessageResult(
                message.MessageId,
                message.OrderId,
                "ProcessingError",
                [],
                detail);
        }

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var existingMessage = await db.ProcessedMessages
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.MessageId == message.MessageId, cancellationToken);
        if (existingMessage is not null)
        {
            return DuplicateResult(message, existingMessage);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        db.ProcessedMessages.Add(new ProcessedMessageEntity
        {
            MessageId = message.MessageId,
            OrderId = message.OrderId,
            Version = message.Version,
            Status = "ProcessingError",
            Detail = detail,
            ProcessedAtUtc = DateTimeOffset.UtcNow
        });
        db.ProcessingErrors.Add(new ProcessingErrorEntity
        {
            MessageId = message.MessageId,
            OrderId = message.OrderId,
            Detail = detail,
            OccurredAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ProcessMessageResult(
            message.MessageId,
            message.OrderId,
            "ProcessingError",
            [],
            detail);
    }

    private static ProcessMessageResult DuplicateResult(
        OrderMessage message,
        ProcessedMessageEntity existingMessage) =>
        new(
            message.MessageId,
            message.OrderId,
            "Duplicate",
            [],
            $"Message was already recorded with status '{existingMessage.Status}'.");

    private List<string> Validate(OrderMessage message)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(message.MessageId))
        {
            errors.Add("Message ID is required.");
        }

        if (message.Type is not ("OrderCreated" or "OrderUpdated"))
        {
            errors.Add($"Unsupported message type '{message.Type}'.");
        }

        if (string.IsNullOrWhiteSpace(message.OrderId))
        {
            errors.Add("Order ID is required.");
        }

        if (message.Version <= 0)
        {
            errors.Add("Version must be positive.");
        }

        if (message.SentAt == default)
        {
            errors.Add("SentAt is required.");
        }

        if (message.Payload is null)
        {
            errors.Add("Payload is required.");
            return errors;
        }

        if (string.IsNullOrWhiteSpace(message.Payload.StoreId))
        {
            errors.Add("Store ID is required.");
        }
        else if (configurationProvider.FindStore(message.Payload.StoreId) is null)
        {
            errors.Add($"Unknown store '{message.Payload.StoreId}'.");
        }

        if (string.IsNullOrWhiteSpace(message.Payload.Carrier))
        {
            errors.Add("Carrier is required.");
        }

        if (message.Payload.ShipDate == default)
        {
            errors.Add("Ship date is required.");
        }

        if (message.Payload.Items is null)
        {
            errors.Add("Items array is required.");
        }
        else if (message.Payload.Items.Count == 0)
        {
            errors.Add("At least one item is required.");
        }

        if (message.Payload.Items is not null &&
            message.Payload.Items.Any(item => item is null || string.IsNullOrWhiteSpace(item.Sku) || item.Qty <= 0))
        {
            errors.Add("Every item must have a SKU and a positive quantity.");
        }

        return errors;
    }
}
