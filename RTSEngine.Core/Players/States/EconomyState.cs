using RTSEngine.Core.Map.Runtime;
namespace RTSEngine.Core.Players.States;

public sealed class EconomyState
{
    private readonly Dictionary<ResourceType,int> _resources = new();


    public int Get(ResourceType type)
    {
        return _resources.GetValueOrDefault(type);
    }


    // Internal primitive: the only sanctioned consumer-facing grant is
    // EconomyActions.Grant; TryPay/Refund/Spend drive the simulation
    // from inside Core. No consumer mutates the economy directly.
    internal void Add(
        ResourceType type,
        int amount)
    {
        _resources[type] = _resources.GetValueOrDefault(type) + amount;
    }


    public bool Has(
        ResourceType type,
        int amount)
    {
        return Get(type) >= amount;
    }


    internal void Spend(
        ResourceType type,
        int amount)
    {
        if(!Has(type, amount))
        {
            return;
        }

        _resources[type] -= amount;
    }
}
