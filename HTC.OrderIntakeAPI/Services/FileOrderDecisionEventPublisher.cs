using System.Text;

namespace HTC.OrderIntakeAPI.Services;

public sealed class FileOrderDecisionEventPublisher(
    IConfiguration configuration,
    IWebHostEnvironment environment) : IOrderDecisionEventPublisher
{
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public async Task PublishAsync(
        string payloadJson,
        CancellationToken cancellationToken)
    {
        var configuredPath = configuration["Events:FilePath"] ?? "logs/decision-events.jsonl";
        var path = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(environment.ContentRootPath, configuredPath);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            await File.AppendAllTextAsync(
                path,
                payloadJson + Environment.NewLine,
                Encoding.UTF8,
                cancellationToken);
        }
        finally
        {
            _writeGate.Release();
        }
    }
}
