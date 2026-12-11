using HTC.OrderIntakeAPI.Models.Core;

namespace HTC.OrderIntakeAPI.Services;

public interface ICapacityConfigurationProvider
{
    CapacityConfiguration Configuration { get; }
    StoreDefinition? FindStore(string storeId);
    CarrierDefinition? FindCarrier(string carrierCode);
}
