using RTSEngine.Core.Entities.Definitions;
using RTSEngine.Core.Entities.Units;
using RTSEngine.Core.Map.Runtime;

namespace RTSEngine.Core.Entities.States;

public class CombatState
{
    public CombatPhase Phase { get; internal set; }
    public int? TargetEntityId { get; internal set; }
    public int CooldownTicks { get; internal set; }

    public int MeleeAttack { get; internal set; }
    public int RangedAttack { get; internal set; }
    public int AttackRange { get; internal set; }
    public int AttackCooldownTicks { get; internal set; }
    public int MeleeArmor { get; internal set; }
    public int RangedArmor { get; internal set; }
    public EntityCategory? BonusVs { get; internal set; }
    public int BonusDamage { get; internal set; }
    public GridPosition? TargetGroundPosition { get; internal set; }

    // Player order (attack-move / guard) kept across an engagement; persisted in the save.
    public CombatPhase? ResumePhase { get; internal set; }
    public GridPosition? ResumeDestination { get; internal set; }

    public bool IsOnCooldown => CooldownTicks > 0;
    public bool IsRanged => AttackRange > 1;

    public CombatState() { }

    public CombatState(UnitDefinition definition)
    {
        MeleeAttack = definition.MeleeAttack;
        RangedAttack = definition.RangedAttack;
        AttackRange = definition.AttackRange;
        AttackCooldownTicks = definition.AttackCooldownTicks;
        MeleeArmor = definition.MeleeArmor;
        RangedArmor = definition.RangedArmor;
        BonusVs = definition.BonusVs;
        BonusDamage = definition.BonusDamage;
    }

    public CombatState(BuildingDefinition definition)
    {
        RangedAttack = definition.Attack;
        AttackRange = definition.AttackRange;
        AttackCooldownTicks = definition.AttackCooldownTicks;
        MeleeArmor = definition.MeleeArmor;
        RangedArmor = definition.RangedArmor;
    }

    public int GetAttackDamage(bool isRangedAttack)
    {
        return isRangedAttack ? RangedAttack : MeleeAttack;
    }

    internal void TickCooldown()
    {
        if (CooldownTicks > 0)
        {
            CooldownTicks--;
        }
    }

    internal void ResetCooldown()
    {
        CooldownTicks = AttackCooldownTicks;
    }

    internal void Clear()
    {
        Phase = CombatPhase.Idle;
        TargetEntityId = null;
        TargetGroundPosition = null;
        CooldownTicks = 0;
        ResumePhase = null;
        ResumeDestination = null;
    }
}
