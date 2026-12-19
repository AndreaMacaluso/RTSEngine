using RTSEngine.Core.Entities.Definitions;
using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Players;


namespace RTSEngine.Core.Actions;

public static class EconomyActions
{
    public static bool CanAfford(
        Player player,
        IEnumerable<ResourceCost> costs)
    {
        foreach(var cost in costs)
        {
            if(!player.Economy.Has(
                cost.Type,
                cost.Amount))
            {
                return false;
            }
        }

        return true;
    }


    internal static bool TryPay(
        Player player,
        IEnumerable<ResourceCost> costs)
    {
        if(!CanAfford(player,costs))
        {
            return false;
        }


        foreach(var cost in costs)
        {
            player.Economy.Spend(
                cost.Type,
                cost.Amount);
        }


        return true;
    }


    internal static void Refund(
        Player player,
        IEnumerable<ResourceCost> costs)
    {
        foreach(var cost in costs)
        {
            player.Economy.Add(
                cost.Type,
                cost.Amount);
        }
    }


    // Sanctioned way to give resources (starting conditions, scenario
    // bonuses, debug commands). Non-positive amounts are ignored: a
    // negative grant would silently subtract.
    public static void Grant(
        Player player,
        IEnumerable<ResourceCost> costs)
    {
        foreach(var cost in costs)
        {
            Grant(
                player,
                cost.Type,
                cost.Amount);
        }
    }


    public static void Grant(
        Player player,
        ResourceType type,
        int amount)
    {
        if(amount <= 0)
        {
            return;
        }

        player.Economy.Add(
            type,
            amount);
    }
}