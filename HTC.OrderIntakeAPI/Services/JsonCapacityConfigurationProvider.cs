using System.Text.Json;
using System.Text.Json.Serialization;
using HTC.OrderIntakeAPI.Models.Core;

namespace HTC.OrderIntakeAPI.Services;

public sealed class JsonCapacityConfigurationProvider : ICapacityConfigurationProvider
{
    public JsonCapacityConfigurationProvider(
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        var configuredPath = configuration["Data:CapacityFile"] ?? "data/capacity-config.json";
        var path = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(environment.ContentRootPath, configuredPath);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Capacity configuration file was not found: {path}", path);
        }

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        Configuration = JsonSerializer.Deserialize<CapacityConfiguration>(
            File.ReadAllText(path),
            options) ?? throw new InvalidDataException("Capacity configuration file is empty.");
        ValidateConfiguration();
    }

    public CapacityConfiguration Configuration { get; }

    public StoreDefinition? FindStore(string storeId) =>
        Configuration.Stores.FirstOrDefault(store =>
            store.StoreId.Equals(storeId, StringComparison.OrdinalIgnoreCase));

    public CarrierDefinition? FindCarrier(string carrierCode) =>
        Configuration.Carriers.FirstOrDefault(carrier =>
            carrier.CarrierCode.Equals(carrierCode, StringComparison.OrdinalIgnoreCase));

    private void ValidateConfiguration()
    {
        if (Configuration.Stores.Count == 0 || Configuration.Carriers.Count == 0)
        {
            throw new InvalidDataException("Capacity configuration must define stores and carriers.");
        }

        if (Configuration.Stores
                .Select(store => store.StoreId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() != Configuration.Stores.Count ||
            Configuration.Carriers
                .Select(carrier => carrier.CarrierCode)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() != Configuration.Carriers.Count)
        {
            throw new InvalidDataException("Store IDs and carrier codes must be unique.");
        }

        foreach (var store in Configuration.Stores)
        {
            if (string.IsNullOrWhiteSpace(store.StoreId) || string.IsNullOrWhiteSpace(store.TimeZone))
            {
                throw new InvalidDataException("Every store must have a store ID and time zone.");
            }

            try
            {
                _ = TimeZoneInfo.FindSystemTimeZoneById(store.TimeZone);
            }
            catch (TimeZoneNotFoundException exception)
            {
                throw new InvalidDataException(
                    $"Store '{store.StoreId}' uses unknown time zone '{store.TimeZone}'.",
                    exception);
            }

            if (store.BaseSchedules.Count == 0)
            {
                throw new InvalidDataException($"Store '{store.StoreId}' has no base capacity schedules.");
            }

            if (store.Carriers.Any(code => FindCarrier(code) is null))
            {
                throw new InvalidDataException($"Store '{store.StoreId}' references an undefined carrier.");
            }

            if (store.BaseSchedules.Any(schedule => schedule.Days.Values.Any(
                    capacity => capacity.MaxOrders < 0 || capacity.MaxItems < 0)) ||
                store.Overrides.Any(capacity => capacity.MaxOrders < 0 || capacity.MaxItems < 0))
            {
                throw new InvalidDataException($"Store '{store.StoreId}' has negative capacity.");
            }
        }

        if (Configuration.Carriers.Any(carrier =>
                carrier.FulfillmentBufferMinutes < 0 || carrier.StagingBufferMinutes < 0))
        {
            throw new InvalidDataException("Carrier buffer minutes cannot be negative.");
        }
    }
}
