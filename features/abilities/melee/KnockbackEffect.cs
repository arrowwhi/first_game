using Game.Enemies;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект отбрасывания (<see cref="KnockbackDef"/>): на каждое попадание оружием ближнего боя в руках героя
/// (<see cref="RunCombatEvents.WeaponHit"/>) толкает задетого врага от героя (<see cref="KnockbackStatus"/>).
/// Не отбрасываются: босс (черновик: он слишком тяжёлый, и его приёмы держатся на месте) и враг во время рывка
/// (рывок сам ведёт тело и попаданием не сбивается). Урон способностей (вихрь клинков) сюда не приходит.
/// </summary>
public sealed class KnockbackEffect : WeaponAbilityEffect
{
    private readonly KnockbackDef _def;

    public KnockbackEffect(KnockbackDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>Сколько раз эффект отбросил врага за заход. Для проверок.</summary>
    public int KnockCount { get; private set; }

    protected override void OnAttached() => Context.Events.WeaponHit += OnWeaponHit;

    protected override void OnDetached() => Context.Events.WeaponHit -= OnWeaponHit;

    /// <summary>Можно ли отбросить этого врага сейчас: жив, не босс, не в рывке.</summary>
    public static bool CanKnockBack(Enemy enemy) =>
        GodotObject.IsInstanceValid(enemy) && !enemy.IsDead && enemy.Def is not BossDef
        && enemy.StateMachine.Current is not DashState;

    private void OnWeaponHit(Weapon weapon, HurtboxComponent target, float damage, bool isCritical)
    {
        if (IsWielded(weapon) && TryKnockBack(Context.Hero, target, _def.Speed, _def.Duration))
            KnockCount++;
    }

    /// <summary>
    /// Отбросить врага с этой зоной получения урона от героя; false — отбросить нельзя (<see cref="CanKnockBack"/>).
    /// Общее для карточки «отбрасывание» и таланта «Сбить с ног».
    /// </summary>
    public static bool TryKnockBack(Hero hero, HurtboxComponent target, float speed, float duration)
    {
        if (!GodotObject.IsInstanceValid(hero) || !GodotObject.IsInstanceValid(target))
            return false;
        // Убитый ударом враг уже не в группе врагов: FindEnemy вернёт null.
        if (FindEnemy(target.Stats) is not Enemy enemy || !CanKnockBack(enemy))
            return false;

        Vector3 away = enemy.GlobalPosition - hero.GlobalPosition;
        away.Y = 0f;
        // Враг ровно в центре героя: толкаем вперёд по взгляду героя (перед — локальная −Z).
        Vector3 direction = away.LengthSquared() > 1e-4f ? away.Normalized() : -hero.GlobalBasis.Z;
        return KnockbackStatus.Apply(enemy, direction * speed, duration) != null;
    }
}
