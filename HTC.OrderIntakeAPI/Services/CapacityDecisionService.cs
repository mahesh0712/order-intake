using HTC.OrderIntakeAPI.Models.Core;

namespace HTC.OrderIntakeAPI.Services;

public sealed class CapacityDecisionService(ICapacityConfigurationProvider configurationProvider)
{
    public CapacityResolution ResolveCapacity(StoreDefinition store, DateOnly date)
    {
        if (store.ShutOffs.FirstOrDefault(shutOff => shutOff.Date == date) is { } shutOff)
        {
            return new CapacityResolution(0, 0, "shut-off", shutOff.Reason);
        }

        if (store.Overrides.FirstOrDefault(capacityOverride => capacityOverride.Date == date) is { } capacityOverride)
        {
            return new CapacityResolution(
                capacityOverride.MaxOrders,
                capacityOverride.MaxItems,
                "override",
                capacityOverride.Reason);
        }

        var schedule = store.BaseSchedules
            .Where(item => item.EffectiveFrom <= date)
            .MaxBy(item => item.EffectiveFrom)
            ?? throw new InvalidOperationException(
                $"Store '{store.StoreId}' has no base schedule effective on {date:yyyy-MM-dd}.");

        if (!schedule.Days.TryGetValue(date.DayOfWeek, out var dailyCapacity))
        {
            throw new InvalidDataException(
                $"Store '{store.StoreId}' has no capacity for {date.DayOfWeek}.");
        }

        return new CapacityResolution(
            dailyCapacity.MaxOrders,
            dailyCapacity.MaxItems,
            "base",
            null);
    }

    public DecisionEvaluation Evaluate(
        OrderMessage message,
        StoreDefinition store,
        long committedOrders,
        long committedItems)
    {
        var itemCount = message.Payload.Items.Sum(item => (long)item.Qty);
        var capacity = ResolveCapacity(store, message.Payload.ShipDate);
        var carrier = configurationProvider.FindCarrier(message.Payload.Carrier);
        CarrierSchedule? schedule = carrier is null
            ? null
            : BuildCarrierSchedule(store, message.Payload.ShipDate, carrier);
        var reasons = new List<string>();

        if (capacity.Source == "shut-off")
        {
            reasons.Add("STORE_SHUT_OFF");
        }

        if (committedOrders + 1 > capacity.MaxOrders)
        {
            reasons.Add("NO_ORDER_CAPACITY");
        }

        if (committedItems + itemCount > capacity.MaxItems)
        {
            reasons.Add("NO_ITEM_CAPACITY");
        }

        var carrierAvailable =
            store.Carriers.Contains(message.Payload.Carrier, StringComparer.OrdinalIgnoreCase) &&
            carrier is not null &&
            !carrier.BlackoutDates.Contains(message.Payload.ShipDate);
        if (!carrierAvailable)
        {
            reasons.Add("CARRIER_UNAVAILABLE");
        }

        if (schedule is not null && message.SentAt.ToUniversalTime() > schedule.CutoffUtc)
        {
            reasons.Add("PAST_CUTOFF");
        }

        return new DecisionEvaluation(
            reasons.Count == 0,
            reasons,
            capacity,
            schedule,
            itemCount);
    }

    public CarrierSchedule BuildCarrierSchedule(
        StoreDefinition store,
        DateOnly shipDate,
        CarrierDefinition carrier)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(store.TimeZone);
        var cutoff = GetLocalAndUtc(
            shipDate,
            carrier.PickupWindow.Start,
            -carrier.FulfillmentBufferMinutes,
            timeZone);
        var staging = GetLocalAndUtc(
            shipDate,
            carrier.PickupWindow.Start,
            -carrier.StagingBufferMinutes,
            timeZone);

        return new CarrierSchedule(
            carrier.CarrierCode,
            cutoff.Local,
            cutoff.Utc,
            staging.Local,
            staging.Utc);
    }

    private static (DateTimeOffset Local, DateTimeOffset Utc) GetLocalAndUtc(
        DateOnly date,
        TimeOnly time,
        int adjustmentMinutes,
        TimeZoneInfo timeZone)
    {
        var localDateTime = DateTime.SpecifyKind(
            date.ToDateTime(time).AddMinutes(adjustmentMinutes),
            DateTimeKind.Unspecified);
        var utcDateTime = TimeZoneInfo.ConvertTimeToUtc(localDateTime, timeZone);
        var offset = timeZone.GetUtcOffset(localDateTime);
        return (
            new DateTimeOffset(localDateTime, offset),
            new DateTimeOffset(utcDateTime, TimeSpan.Zero));
    }
}
