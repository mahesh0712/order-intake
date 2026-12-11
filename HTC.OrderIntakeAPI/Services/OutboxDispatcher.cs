using Microsoft.EntityFrameworkCore;

namespace HTC.OrderIntakeAPI.Services;

public sealed class OutboxDispatcher(
    IDbContextFactory<AppDbContext> contextFactory,
    IOrderDecisionEventPublisher publisher) : IOutboxDispatcher
{
    private readonly SemaphoreSlim _dispatchGate = new(1, 1);

    public async Task DispatchPendingAsync(CancellationToken cancellationToken)
    {
        await _dispatchGate.WaitAsync(cancellationToken);
        try
        {
            await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
            var pendingEvents = (await db.DecisionOutbox
                .Where(item => item.PublishedAtUtc == null)
                .ToListAsync(cancellationToken))
                .OrderBy(item => item.CreatedAtUtc)
                .ToArray();

            foreach (var pendingEvent in pendingEvents)
            {
                await publisher.PublishAsync(pendingEvent.PayloadJson, cancellationToken);
                pendingEvent.PublishedAtUtc = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        finally
        {
            _dispatchGate.Release();
        }
    }
}
