using RTSEngine.Core.Map.Runtime;
using RTSEngine.Core.Entities.States;
using RTSEngine.Core.Entities.Definitions;

namespace RTSEngine.Core.Entities.Units;

public sealed class Unit : Entity, IHittable
{
    public int OwnerId { get; init; }
    public UnitDefinition Definition { get;}
    public HealthComponent Health { get; }
    public CombatState Combat { get; }
    public bool IsDead => Health.IsDead;
    internal void TakeDamage(int amount) => Health.TakeDamage(amount);

    // Explicit: the interface is engine-internal, so the implementation
    // must not open a public damage entry point on the entity.
    void IHittable.TakeDamage(int amount) => Health.TakeDamage(amount);
    public MovementState Movement { get; }
    public GatherState Gather { get; }
    public BuildState Build { get; }
    public override bool IsBlocking => !IsDead;
    public Unit(
        int ownerId,
        GridPosition position,
        UnitDefinition definition
        )
        {
            Definition = definition;
            OwnerId = ownerId;
            Position = position;
            Health = new HealthComponent(definition.MaxHealth, definition.MaxHealth);
            Movement = new MovementState(definition);
            Gather = new GatherState(definition);
            Build = new BuildState();
            Combat = new CombatState(definition);
        }
}

