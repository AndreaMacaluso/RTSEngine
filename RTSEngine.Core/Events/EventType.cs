namespace RTSEngine.Core.Events;

public enum EventType
{
    None = 0,
    UnitDied = 1,
    UnitRemoved = 2,
    UnitSpawned = 3,
    BuildingDied = 4,
    BuildingRemoved = 5,
    ConstructionCompleted = 6,
    DamageDealt = 7,
    CommandRejected = 8,
    MatchEnded = 9
}
