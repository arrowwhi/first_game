using System;
using Game.Core.Abilities;
using Game.Core.Combat;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект вихря клинков (<see cref="WhirlwindDef"/>): по Q/E — удар по площади (<see cref="AreaStrike"/> без задержки)
/// по кругу вокруг героя. Удар — дочерний узел героя: круг и вспышка идут вместе с ним. Урон растёт от усилений силы,
/// радиус — от усилений площади. Каждое применение сообщает событием <see cref="Spun"/>: на нём держится
/// «Двойной оборот» (<see cref="DoubleSpinEffect"/>).
/// </summary>
public sealed class WhirlwindEffect : ActiveAbilityEffect
{
    private readonly WhirlwindDef _def;

    public WhirlwindEffect(WhirlwindDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>Вихрь применён: первый удар уже запущен.</summary>
    // Action без параметров — как std::function<void()>.
    public event Action? Spun;

    /// <summary>Урон удара с усилениями, до характеристик, крита и брони.</summary>
    public float Damage => Scaled(ActiveParam.Power, _def.Damage);

    /// <summary>Радиус круга с усилениями, м.</summary>
    public float Radius => Scaled(ActiveParam.Area, _def.Radius);

    protected override float BaseManaCost => _def.ManaCost;

    protected override float BaseCooldown => _def.Cooldown;

    public override bool CanActivate()
    {
        if (_def.StrikeScene != null)
            return true;
        GD.PushError($"{nameof(WhirlwindEffect)}: в {_def.Id} не задана сцена удара (StrikeScene), вихрь не сработает.");
        return false;
    }

    public override void Activate()
    {
        Strike(0f, 1f);
        Spun?.Invoke();
    }

    /// <summary>
    /// Удар вихря вокруг героя через <paramref name="delay"/> секунд с долей урона <paramref name="damageFactor"/>.
    /// Числа (урон, радиус) — нынешние, с усилениями. Возвращает удар; null — сцена не задана или героя нет.
    /// Зовёт <see cref="Activate"/> и механическое усиление «Двойной оборот».
    /// </summary>
    public AreaStrike? Strike(float delay, float damageFactor)
    {
        Hero hero = Context.Hero;
        if (_def.StrikeScene == null || !GodotObject.IsInstanceValid(hero) || !hero.IsInsideTree())
            return null;

        var strike = _def.StrikeScene.Instantiate<AreaStrike>();
        // Дочерний узел героя: круг стоит под ногами и идёт вместе с ним, а не остаётся там, где вихрь начался.
        hero.AddChild(strike);
        strike.Launch(new AreaStrikeLaunch
        {
            Position = hero.GlobalPosition,
            Radius = Radius,
            Delay = delay,
            Damage = Damage * damageFactor,
            WeaponType = WeaponType.Melee,
            TargetHurtboxMask = Layers.EnemyHurtbox,
            AttackerStats = hero.Stats,
        });
        return strike;
    }
}
