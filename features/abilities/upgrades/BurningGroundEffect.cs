using Game.Core.Combat;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект «Горящей земли» (<see cref="BurningGroundDef"/>): на каждый взрыв огненного шара
/// (<see cref="FireballEffect.Exploded"/>) ставит в ту же точку Strikes ударов по площади с задержками
/// Interval, 2 × Interval… Задержку отсчитывает сам удар (<see cref="AreaStrike"/>), таймеров нет: удары — узлы мира
/// и пропадают вместе со сценой.
/// </summary>
public sealed class BurningGroundEffect : UpgradeEffect<FireballEffect>
{
    private readonly BurningGroundDef _def;

    public BurningGroundEffect(BurningGroundDef def)
        : base(def)
    {
        _def = def;
    }

    // Эффект шара живёт весь заход, а усиление может отключиться раньше: отписка обязательна.
    protected override void OnTargetAttached(FireballEffect target) => target.Exploded += OnExploded;

    protected override void OnTargetDetached(FireballEffect target) => target.Exploded -= OnExploded;

    private void OnExploded(Vector3 position, float radius)
    {
        if (_def.StrikeScene == null)
        {
            GD.PushError($"{nameof(BurningGroundEffect)}: в {_def.Id} не задана сцена удара (StrikeScene).");
            return;
        }
        Node parent = Context.ProjectileParent;
        if (!GodotObject.IsInstanceValid(parent) || !parent.IsInsideTree())
            return;

        StatsComponent? attackerStats = GodotObject.IsInstanceValid(Context.Hero) ? Context.Hero.Stats : null;
        for (int i = 1; i <= _def.Strikes; i++)
        {
            var strike = _def.StrikeScene.Instantiate<AreaStrike>();
            parent.AddChild(strike);
            strike.Launch(new AreaStrikeLaunch
            {
                Position = position,
                Radius = radius * _def.RadiusFactor,
                Delay = _def.Interval * i,
                Damage = _def.Damage,
                WeaponType = WeaponType.Magic,
                TargetHurtboxMask = Layers.EnemyHurtbox,
                AttackerStats = attackerStats,
            });
        }
    }
}
