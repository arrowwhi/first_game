using System;
using Game.Enemies;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Общая часть эффектов способностей оружия (шаг 8, DESIGN.md 6.5: ближний бой, дальнобойное, магическое).
/// Способность привязана к типу оружия числом <see cref="AbilityDef.Weapon"/>; эффект действует, только когда
/// в руках героя оружие этого типа в момент события (<see cref="IsWielded"/>). После смены оружия на другое
/// эффект молчит, после смены обратно — снова действует. Отбор при предложении — по двум надетым, это Core.
/// </summary>
public abstract class WeaponAbilityEffect : AbilityEffect
{
    protected WeaponAbilityEffect(AbilityDef def)
        : base(def)
    {
    }

    /// <summary>
    /// Это оружие сейчас в руках героя и его тип — тип способности. Удалённое оружие и способность без привязки — false.
    /// </summary>
    protected bool IsWielded(Weapon? weapon) =>
        weapon != null && GodotObject.IsInstanceValid(weapon) && weapon == Context.Hero.Weapon
        && Def.WeaponTypeOrNull is { } type && weapon.Def?.Type == type;

    /// <summary>
    /// Сделать что-то с каждым оружием героя типа <typeparamref name="TWeapon"/> в обоих слотах (множители широкого
    /// замаха и площади: оружие в запасном слоте тоже получает их, но бьёт только из рук).
    /// </summary>
    // Обобщённый метод с ограничением where — как шаблон C++ с требованием «TWeapon — наследник Weapon».
    protected void ForEachHeroWeapon<TWeapon>(Action<TWeapon> action)
        where TWeapon : Weapon
    {
        Hero hero = Context.Hero;
        if (!GodotObject.IsInstanceValid(hero))
            return;
        for (int i = 0; i < Hero.SlotCount; i++)
        {
            if (hero.GetWeapon(i) is TWeapon weapon && GodotObject.IsInstanceValid(weapon))
                action(weapon);
        }
    }

    /// <summary>
    /// Живой враг захода, чьи это характеристики (зона получения урона и зона атаки врага ссылаются на его
    /// StatsComponent). Ищет среди группы врагов; null — не враг, уже мёртв или удалён.
    /// </summary>
    // internal — видно всей сборке: «Сбить с ног» (эффект таланта) ищет врага так же.
    internal static Enemy? FindEnemy(StatsComponent? stats)
    {
        if (stats == null || !GodotObject.IsInstanceValid(stats) || !stats.IsInsideTree())
            return null;
        // В группе enemies только живые (Enemy.Die убирает из неё): мёртвому шипы и отброс не нужны.
        foreach (Node node in stats.GetTree().GetNodesInGroup(Groups.Enemies))
        {
            if (node is Enemy enemy && enemy.Stats == stats && !enemy.IsDead)
                return enemy;
        }
        return null;
    }

    /// <summary>
    /// Зона получения урона врага (первый дочерний HurtboxComponent): через неё урон способности проходит, как удар —
    /// с сигналом HitResolved (цифры урона) и, если не «без реакции», HitTaken (реакция врага). null — зоны нет.
    /// </summary>
    protected static HurtboxComponent? HurtboxOf(Node owner)
    {
        foreach (Node child in owner.GetChildren())
        {
            if (child is HurtboxComponent hurtbox)
                return hurtbox;
        }
        return null;
    }
}
