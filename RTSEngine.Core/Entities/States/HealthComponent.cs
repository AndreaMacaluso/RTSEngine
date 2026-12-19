namespace RTSEngine.Core.Entities.States;

public class HealthComponent
{
    public int MaxHealth { get; }
    // Setter internal - Core mutates via TakeDamage/ctor only;
    // setup writes go through BuildingFactory.CreateCompleted (tests: IVT).
    public int CurrentHealth { get; internal set; }
    public bool IsDead => CurrentHealth <= 0;

    public HealthComponent(int maxHealth, int startHealth)
    {
        MaxHealth = maxHealth;
        CurrentHealth = startHealth;
    }

    internal void TakeDamage(int amount)
    {
        if (amount <= 0) return;
        CurrentHealth -= amount;
        if (CurrentHealth < 0) CurrentHealth = 0;
    }
}
