using Game.Core.Combat;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект увеличенной площади (<see cref="MagicAreaDef"/>). Удар по площади: MagicWeapon.AreaRadiusScale = 1 + доля
/// × взятия на посохах героя в обоих слотах, переставляется по Hero.WeaponsChanged, при отключении — 1.
/// Наводящийся снаряд: на каждый снаряд посоха в руках (<see cref="RunCombatEvents.ProjectileLaunched"/>)
/// подписка на его попадание; попадание — взрыв <see cref="AreaStrike"/> в точке цели. Взрыв идёт не через оружие:
/// он не даёт «при попадании оружием» и цепной молнии.
/// </summary>
public sealed class MagicAreaEffect : WeaponAbilityEffect
{
    private readonly MagicAreaDef _def;
    private bool _warnedNoScene;

    public MagicAreaEffect(MagicAreaDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>Множитель радиуса удара по площади при нынешнем числе взятий.</summary>
    public float AreaScale => 1f + _def.AreaPercentPerTake * TimesTaken;

    /// <summary>Радиус взрыва наводящегося снаряда при нынешнем числе взятий, м.</summary>
    public float BurstRadius => _def.BurstRadiusPerTake * TimesTaken;

    /// <summary>Сколько взрывов поставил эффект за заход. Для проверок.</summary>
    public int BurstCount { get; private set; }

    protected override void OnTaken(int timesTaken)
    {
        if (IsAttached)
            Apply();
    }

    protected override void OnAttached()
    {
        Context.Hero.WeaponsChanged += Apply;
        Context.Events.ProjectileLaunched += OnProjectileLaunched;
        Apply();
    }

    protected override void OnDetached()
    {
        Context.Events.ProjectileLaunched -= OnProjectileLaunched;
        if (!GodotObject.IsInstanceValid(Context.Hero))
            return;
        Context.Hero.WeaponsChanged -= Apply;
        ForEachHeroWeapon<MagicWeapon>(weapon => weapon.AreaRadiusScale = 1f);
    }

    private void Apply() => ForEachHeroWeapon<MagicWeapon>(weapon => weapon.AreaRadiusScale = AreaScale);

    private void OnProjectileLaunched(Weapon weapon, Projectile projectile)
    {
        if (!IsWielded(weapon) || weapon is not MagicWeapon { Form: MagicForm.Homing })
            return;

        // Урон взрыва — от урона снаряда в момент выстрела (урон оружия до характеристик).
        float damage = weapon.Damage * _def.BurstDamageFactor;
        // Снаряд живёт меньше эффекта, подписка уходит вместе с ним. Лямбда помнит оружие и урон (замыкание).
        projectile.Hit += (target, _, _) =>
        {
            // «В момент события»: взрыв, только если посох всё ещё в руках и эффект действует.
            if (IsAttached && IsWielded(weapon) && GodotObject.IsInstanceValid(target))
                Burst(target.GlobalPosition, damage);
        };
    }

    private void Burst(Vector3 position, float damage)
    {
        if (_def.BurstScene == null)
        {
            if (!_warnedNoScene)
                GD.PushError($"{nameof(MagicAreaEffect)}: в {_def.Id} не задана сцена взрыва (BurstScene), взрыва нет.");
            _warnedNoScene = true;
            return;
        }

        var strike = _def.BurstScene.Instantiate<AreaStrike>();
        Context.ProjectileParent.AddChild(strike);
        strike.Launch(new AreaStrikeLaunch
        {
            Position = position,
            Radius = BurstRadius,
            Delay = 0f,
            Damage = damage,
            WeaponType = WeaponType.Magic,
            TargetHurtboxMask = Layers.EnemyHurtbox,
            AttackerStats = Context.Hero.Stats,
        });
        BurstCount++;
    }
}
