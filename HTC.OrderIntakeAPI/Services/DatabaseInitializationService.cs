using Microsoft.EntityFrameworkCore;

namespace HTC.OrderIntakeAPI.Services;

public sealed class DatabaseInitializationService(
    IDbContextFactory<AppDbContext> contextFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await db.Database.EnsureCreatedAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
