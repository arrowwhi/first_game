using System;
using Game.Core.Abilities;
using Game.Player;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект лечения (<see cref="HealDef"/>): по Q/E лечит героя на Amount с усилениями силы
/// (<see cref="ActiveParam.Power"/>), HealthComponent.Heal сам не лечит выше максимума. При полном здоровье
/// <see cref="CanActivate"/> отвечает «нельзя»: мана не тратится, перезарядка не идёт. Каждое применение сообщает
/// событием <see cref="Healed"/>: на нём держится «Защитная вспышка» (<see cref="ProtectiveFlashEffect"/>).
/// </summary>
public sealed class HealEffect : ActiveAbilityEffect
{
    private readonly HealDef _def;

    public HealEffect(HealDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>Лечение применено: сколько здоровья реально вернулось (не больше, чем не хватало до максимума).</summary>
    public event Action<float>? Healed;

    /// <summary>Сколько лечит одно применение с усилениями, ед.</summary>
    public float Amount => Scaled(ActiveParam.Power, _def.Amount);

    protected override float BaseManaCost => _def.ManaCost;

    protected override float BaseCooldown => _def.Cooldown;

    // Полное здоровье — лечить нечего: удобнее игроку, чем потратить ману впустую.
    public override bool CanActivate()
    {
        Hero hero = Context.Hero;
        return GodotObject.IsInstanceValid(hero) && hero.Health.Current < hero.Health.MaxHealth;
    }

    public override void Activate()
    {
        Hero hero = Context.Hero;
        float before = hero.Health.Current;
        hero.Health.Heal(Amount);

        if (_def.FlashScene != null)
        {
            // Вспышка — дочерний узел героя, идёт вместе с ним и удаляется сама.
            var flash = _def.FlashScene.Instantiate<HealFlash>();
            hero.AddChild(flash);
        }

        Healed?.Invoke(hero.Health.Current - before);
    }
}
