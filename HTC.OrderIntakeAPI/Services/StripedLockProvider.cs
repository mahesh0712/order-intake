namespace HTC.OrderIntakeAPI.Services;

public sealed class StripedLockProvider
{
    private const int StripeCount = 64;
    private readonly SemaphoreSlim[] _entityLocks = CreateLocks();
    private readonly SemaphoreSlim[] _capacityLocks = CreateLocks();
    private readonly SemaphoreSlim _sqliteWriteLock = new(1, 1);

    public async ValueTask<IAsyncDisposable> AcquireAsync(
        CancellationToken cancellationToken,
        params string[] keys)
    {
        if (keys.Length == 0)
        {
            return new LockLease([]);
        }

        var capacityKeys = keys.All(key => key.StartsWith("capacity:", StringComparison.Ordinal));
        if (!capacityKeys && keys.Any(key => key.StartsWith("capacity:", StringComparison.Ordinal)))
        {
            throw new ArgumentException("Entity and capacity locks must be acquired separately.", nameof(keys));
        }

        var locks = capacityKeys ? _capacityLocks : _entityLocks;
        var stripes = keys
            .Select(key => (StringComparer.Ordinal.GetHashCode(key) & int.MaxValue) % StripeCount)
            .Distinct()
            .Order()
            .Select(index => locks[index])
            .ToArray();
        var acquired = new List<SemaphoreSlim>(stripes.Length);

        try
        {
            foreach (var stripe in stripes)
            {
                await stripe.WaitAsync(cancellationToken);
                acquired.Add(stripe);
            }

            return new LockLease(acquired.ToArray());
        }
        catch
        {
            for (var index = acquired.Count - 1; index >= 0; index--)
            {
                acquired[index].Release();
            }

            throw;
        }
    }

    public async ValueTask<IAsyncDisposable> AcquirePersistenceWriteLockAsync(
        string? providerName,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(
                providerName,
                "Microsoft.EntityFrameworkCore.Sqlite",
                StringComparison.Ordinal))
        {
            return new LockLease([]);
        }

        await _sqliteWriteLock.WaitAsync(cancellationToken);
        return new LockLease([_sqliteWriteLock]);
    }

    private static SemaphoreSlim[] CreateLocks() =>
        Enumerable.Range(0, StripeCount)
            .Select(_ => new SemaphoreSlim(1, 1))
            .ToArray();

    private sealed class LockLease(SemaphoreSlim[] locks) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            for (var index = locks.Length - 1; index >= 0; index--)
            {
                locks[index].Release();
            }

            return ValueTask.CompletedTask;
        }
    }
}
