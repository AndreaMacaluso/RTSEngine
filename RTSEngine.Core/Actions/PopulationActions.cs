using RTSEngine.Core.Players;

namespace RTSEngine.Core.Actions;

public static class PopulationActions
{
    public static bool CanAddPopulation(
        Player player,
        int amount)
    {
        return
            player.Population.Current + player.Population.Reserved + amount <= player.Population.Capacity;
    }

    internal static void AddPopulation(
        Player player,
        int amount)
    {
        player.Population.Current += amount;
    }

    internal static bool TryReservePopulation(
        Player player,
        int amount)
    {
        if (!CanAddPopulation(player, amount))
        {
            return false;
        }

        player.Population.Reserved += amount;
        return true;
    }

    internal static void CompleteReservedPopulation(
        Player player,
        int amount)
    {
        if (amount > player.Population.Reserved)
        {
            throw new InvalidOperationException(
                "Cannot complete more population than is reserved.");
        }

        player.Population.Reserved -= amount;
        player.Population.Current += amount;
    }

    internal static void ReleaseReservedPopulation(
        Player player,
        int amount)
    {
        if (amount > player.Population.Reserved)
        {
            throw new InvalidOperationException(
                "Cannot release more population than is reserved.");
        }

        player.Population.Reserved -= amount;
    }

    internal static void RemovePopulation(
        Player player,
        int amount)
    {
        player.Population.Current = Math.Max(0, player.Population.Current - amount);
    }

    internal static void IncreaseCap(
        Player player,
        int amount,
        int maxCapacity = int.MaxValue)
    {
        player.Population.Capacity = Math.Min(
            player.Population.Capacity + amount,
            maxCapacity);
    }

    internal static void DecreaseCap(
        Player player,
        int amount)
    {
        player.Population.Capacity =
            Math.Max(
                0,
                player.Population.Capacity - amount);
    }
}
