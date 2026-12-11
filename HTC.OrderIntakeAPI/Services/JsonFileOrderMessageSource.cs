using System.Text.Json;
using HTC.OrderIntakeAPI.Models.Core;

namespace HTC.OrderIntakeAPI.Services;

public sealed class JsonFileOrderMessageSource(
    IConfiguration configuration,
    IWebHostEnvironment environment) : IOrderMessageSource
{
    public async Task<IReadOnlyList<OrderMessage>> ReadMessagesAsync(
        CancellationToken cancellationToken)
    {
        var configuredPath = configuration["Intake:MessagesFile"] ?? "data/order-messages.json";
        var path = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(environment.ContentRootPath, configuredPath);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Order message file was not found: {path}", path);
        }

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<List<OrderMessage>>(
                   stream,
                   new JsonSerializerOptions(JsonSerializerDefaults.Web),
                   cancellationToken)
               ?? throw new InvalidDataException("Order message file is empty.");
    }
}
