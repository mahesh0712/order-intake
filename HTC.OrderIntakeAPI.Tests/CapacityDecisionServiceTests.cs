using HTC.OrderIntakeAPI.Models.Core;
using HTC.OrderIntakeAPI.Services;

namespace HTC.OrderIntakeAPI.Tests;

public sealed class CapacityDecisionServiceTests
{
    [Fact]
    public void ResolveCapacityUsesLatestEffectiveBaseSchedule()
    {
        var configuration = CreateConfiguration();
        var store = configuration.Stores[0];
        store = new StoreDefinition
        {
            StoreId = store.StoreId,
            TimeZone = store.TimeZone,
            Carriers = store.Carriers,
            BaseSchedules =
            [
                CreateSchedule(new DateOnly(2026, 1, 5), maxOrders: 2, maxItems: 8),
                CreateSchedule(new DateOnly(2026, 11, 20), maxOrders: 5, maxItems: 20)
            ]
        };
        var service = new CapacityDecisionService(new TestConfigurationProvider(configuration));

        var capacity = service.ResolveCapacity(store, new DateOnly(2026, 11, 23));

        Assert.Equal(5, capacity.MaxOrders);
        Assert.Equal(20, capacity.MaxItems);
        Assert.Equal("base", capacity.Source);
    }

    [Fact]
    public void ShutOffTakesPrecedenceOverDateOverride()
    {
        var store = new StoreDefinition
        {
            StoreId = "101",
            TimeZone = "America/Detroit",
            BaseSchedules = [CreateSchedule(new DateOnly(2026, 1, 5), 3, 12)],
            Overrides = [new CapacityOverride
            {
                Date = new DateOnly(2026, 11, 24),
                MaxOrders = 20,
                MaxItems = 60,
                Reason = "Promo"
            }],
            ShutOffs = [new StoreShutOff
            {
                Date = new DateOnly(2026, 11, 24),
                Reason = "Weather"
            }]
        };
        var service = new CapacityDecisionService(new TestConfigurationProvider(CreateConfiguration()));

        var capacity = service.ResolveCapacity(store, new DateOnly(2026, 11, 24));

        Assert.Equal(0, capacity.MaxOrders);
        Assert.Equal(0, capacity.MaxItems);
        Assert.Equal("shut-off", capacity.Source);
        Assert.Equal("Weather", capacity.Reason);
    }

    [Fact]
    public void EvaluateReportsEveryApplicableRejectionReason()
    {
        var configuration = CreateConfiguration(new DateOnly(2026, 11, 24));
        var store = new StoreDefinition
        {
            StoreId = "101",
            TimeZone = "America/Detroit",
            Carriers = ["PARCEL"],
            BaseSchedules = [CreateSchedule(new DateOnly(2026, 1, 5), 3, 12)],
            ShutOffs = [new StoreShutOff
            {
                Date = new DateOnly(2026, 11, 24),
                Reason = "Weather"
            }]
        };
        var service = new CapacityDecisionService(new TestConfigurationProvider(configuration));
        var message = CreateMessage(
            "m-shutoff",
            new DateOnly(2026, 11, 24),
            new DateTimeOffset(2026, 11, 24, 20, 0, 0, TimeSpan.Zero),
            carrier: "PARCEL",
            itemQuantity: 13);

        var result = service.Evaluate(message, store, committedOrders: 0, committedItems: 0);

        Assert.False(result.Accepted);
        Assert.Equal(
            ["STORE_SHUT_OFF", "NO_ORDER_CAPACITY", "NO_ITEM_CAPACITY", "CARRIER_UNAVAILABLE", "PAST_CUTOFF"],
            result.ReasonCodes);
    }

    [Fact]
    public void SentAtEqualToCutoffIsNotLate()
    {
        var configuration = CreateConfiguration();
        var store = configuration.Stores[0];
        var service = new CapacityDecisionService(new TestConfigurationProvider(configuration));
        var message = CreateMessage(
            "m-cutoff",
            new DateOnly(2026, 11, 23),
            new DateTimeOffset(2026, 11, 23, 16, 0, 0, TimeSpan.Zero));

        var result = service.Evaluate(message, store, committedOrders: 0, committedItems: 0);

        Assert.True(result.Accepted);
        Assert.Empty(result.ReasonCodes);
        Assert.Equal(
            new DateTimeOffset(2026, 11, 23, 11, 0, 0, TimeSpan.FromHours(-5)),
            result.CarrierSchedule!.CutoffLocal);
        Assert.Equal(
            new DateTimeOffset(2026, 11, 23, 16, 0, 0, TimeSpan.Zero),
            result.CarrierSchedule.CutoffUtc);
    }

    private static CapacityConfiguration CreateConfiguration(DateOnly? blackoutDate = null) =>
        new()
        {
            Stores =
            [
                new StoreDefinition
                {
                    StoreId = "101",
                    TimeZone = "America/Detroit",
                    Carriers = ["PARCEL"],
                    BaseSchedules = [CreateSchedule(new DateOnly(2026, 1, 5), 3, 12)]
                }
            ],
            Carriers =
            [
                new CarrierDefinition
                {
                    CarrierCode = "PARCEL",
                    PickupWindow = new PickupWindow { Start = new TimeOnly(12, 0), End = new TimeOnly(15, 0) },
                    FulfillmentBufferMinutes = 60,
                    StagingBufferMinutes = 30,
                    BlackoutDates = blackoutDate is { } date ? [date] : []
                }
            ]
        };

    internal static BaseSchedule CreateSchedule(DateOnly effectiveFrom, int maxOrders, int maxItems)
    {
        var dailyCapacity = new CapacityLimit { MaxOrders = maxOrders, MaxItems = maxItems };
        return new BaseSchedule
        {
            EffectiveFrom = effectiveFrom,
            Days = Enum.GetValues<DayOfWeek>().ToDictionary(day => day, _ => dailyCapacity)
        };
    }

    internal static OrderMessage CreateMessage(
        string messageId,
        DateOnly shipDate,
        DateTimeOffset sentAt,
        string carrier = "PARCEL",
        int itemQuantity = 1,
        string storeId = "101",
        string orderId = "O-1000",
        int version = 1,
        string type = "OrderCreated") =>
        new()
        {
            MessageId = messageId,
            Type = type,
            OrderId = orderId,
            Version = version,
            SentAt = sentAt,
            Payload = new OrderPayload
            {
                StoreId = storeId,
                Carrier = carrier,
                ShipDate = shipDate,
                Items = [new OrderItem { Sku = "SKU-1", Qty = itemQuantity }]
            }
        };

    internal sealed class TestConfigurationProvider(CapacityConfiguration configuration)
        : ICapacityConfigurationProvider
    {
        public CapacityConfiguration Configuration { get; } = configuration;

        public StoreDefinition? FindStore(string storeId) =>
            Configuration.Stores.FirstOrDefault(store => store.StoreId == storeId);

        public CarrierDefinition? FindCarrier(string carrierCode) =>
            Configuration.Carriers.FirstOrDefault(carrier => carrier.CarrierCode == carrierCode);
    }
}
