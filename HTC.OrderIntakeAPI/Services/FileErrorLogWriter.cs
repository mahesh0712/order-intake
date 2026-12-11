using System.Text;
using System.Text.Json;

namespace HTC.OrderIntakeAPI.Services;

public sealed class FileErrorLogWriter(
    IConfiguration configuration,
    IWebHostEnvironment environment) : IErrorLogWriter
{
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public async Task WriteAsync(
        Exception exception,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var configuredPath = configuration["Logging:ErrorFilePath"] ?? "logs/errors.jsonl";
        var path = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(environment.ContentRootPath, configuredPath);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var entry = JsonSerializer.Serialize(new
        {
            timestampUtc = DateTimeOffset.UtcNow,
            method = context.Request.Method,
            path = context.Request.Path.Value,
            exceptionType = exception.GetType().FullName,
            exception.Message,
            exception.StackTrace
        });

        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            await File.AppendAllTextAsync(
                path,
                entry + Environment.NewLine,
                Encoding.UTF8,
                cancellationToken);
        }
        finally
        {
            _writeGate.Release();
        }
    }
}
