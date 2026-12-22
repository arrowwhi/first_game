using Game.Core.Combat;
using Game.Enemies;
using Game.Shared;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект шипов на щите (<see cref="ShieldThornsDef"/>): на каждый удар, принятый щитом героя
/// (<see cref="RunCombatEvents.Blocked"/>), снимает с атакующего долю поглощённого: ReturnPercentPerTake × взятия.
/// Урон идёт в зону получения урона атакующего неблокируемым ударом от щита «без реакции» (react: false): без брони
/// и крита, отклик показывает цифру над ним, но враг не вспыхивает и не оглушается (черновик).
/// Атакующий — враг, чьи характеристики пришли с ударом: ближний удар врага, рывок, стрела лучника (лучник получает
/// урон, где бы он ни стоял). Атакующий неизвестен, мёртв или удалён — ничего. Удар по площади щит не блокирует,
/// поэтому шипов от него нет.
/// </summary>
public sealed class ShieldThornsEffect : WeaponAbilityEffect
{
    private readonly ShieldThornsDef _def;

    public ShieldThornsEffect(ShieldThornsDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>Доля заблокированного урона, которая возвращается при нынешнем числе взятий.</summary>
    public float ReturnFraction => _def.ReturnPercentPerTake * TimesTaken;

    /// <summary>Сколько урона шипы вернули за заход. Для проверок.</summary>
    public float TotalReturned { get; private set; }

    protected override void OnAttached() => Context.Events.Blocked += OnBlocked;

    protected override void OnDetached() => Context.Events.Blocked -= OnBlocked;

    private void OnBlocked(float absorbed, Vector3 sourcePosition, StatsComponent? attacker, WeaponType? weaponType)
    {
        // Щит работает только с оружием ближнего боя в руках; проверка та же, что у остальных способностей оружия.
        if (!IsWielded(Context.Hero.Weapon))
            return;
        if (FindEnemy(attacker) is not Enemy enemy)
            return;

        float amount = absorbed * ReturnFraction;
        if (amount <= 0f)
            return;
        // Через зону получения урона, неблокируемо и без реакции: броня не учитывается (урон уже готовый), отклик
        // показывает цифру над врагом, но HitTaken нет — враг не вспыхивает и не оглушается, иначе каждый удар
        // ближнего врага о поднятый щит прерывал бы его атаки. Источник — щит героя.
        if (HurtboxOf(enemy) is not HurtboxComponent hurtbox)
            return;
        HitResult result = hurtbox.TakeHitDetailed(amount, Context.Hero.Shield.GlobalPosition, unblockable: true, react: false);
        TotalReturned += result.Dealt;
    }
}
