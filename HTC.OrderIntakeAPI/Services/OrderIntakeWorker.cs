using HTC.OrderIntakeAPI.Operations;
using MediatR;

namespace HTC.OrderIntakeAPI.Services;

public sealed class OrderIntakeWorker(
    IServiceScopeFactory scopeFactory,
    IOrderMessageSource messageSource,
    IConfiguration configuration,
    ILogger<OrderIntakeWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var dispatcher = scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>();
            await dispatcher.DispatchPendingAsync(stoppingToken);
        }

        if (!configuration.GetValue("Intake:Enabled", true))
        {
            logger.LogInformation("Order intake is disabled by configuration.");
            return;
        }

        var messages = await messageSource.ReadMessagesAsync(stoppingToken);
        logger.LogInformation("Processing {MessageCount} fixture messages in arrival order.", messages.Count);
        foreach (var message in messages)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            var result = await sender.Send(new ProcessOrderMessageCommand(message), stoppingToken);
            logger.LogInformation(
                "Processed message {MessageId} for order {OrderId}: {Status}.",
                result.MessageId,
                result.OrderId,
                result.Status);

            var dispatcher = scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>();
            await dispatcher.DispatchPendingAsync(stoppingToken);
        }
    }
}
