using Game.Core.Combat;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Enemies;

/// <summary>
/// Удар по площади: замах — жест каста, в начале активной фазы в точку, где цель стоит в этот момент,
/// ставится общий AreaStrike: круг-предупреждение, через задержку удар по зонам героя в радиусе.
/// Числа — из ресурса врага через <see cref="IAreaAttackDef"/> (маг, позже босс).
/// </summary>
/// <remarks>
/// Попадание или смерть в замахе отменяют каст: круг ещё не поставлен. Поставленный круг живёт сам
/// по себе в мире и бьёт, даже если врага сбили или убили: AreaStrike отменить нельзя.
/// Удар бьёт только маской Layers.HeroHurtbox: другие враги в круге урона не получают.
/// </remarks>
[GlobalClass]
public partial class AreaAttackState : EnemyAttackState
{
    private IAreaAttackDef? _area;
    private AreaStrike? _lastStrike;

    /// <summary>Сколько кругов поставило это состояние. Для проверок.</summary>
    public int StrikesPlaced { get; private set; }

    /// <summary>Последний поставленный круг; null, если его не было или он уже удалён.</summary>
    public AreaStrike? LastStrike => _lastStrike != null && IsInstanceValid(_lastStrike) ? _lastStrike : null;

    // Без чисел (ресурс врага не реализует IAreaAttackDef) атака не начинается: см. CanStart.
    public override float Range => _area?.AreaRange ?? 0f;
    protected override float WindupTime => _area?.AreaWindup ?? 0f;
    protected override float ActiveTime => _area?.AreaActiveTime ?? 0f;
    protected override float CooldownTime => _area?.AreaCooldown ?? 0f;

    protected override void OnSetup()
    {
        // `as` — приведение без исключения: null, если тип не тот (как dynamic_cast указателя в C++).
        _area = Enemy.Def as IAreaAttackDef;
        if (_area == null)
            GD.PushError($"{Enemy.Name}: ресурс врага не реализует IAreaAttackDef, удар по площади выключен.");
        else if (_area.AreaScene == null)
            GD.PushError($"{Enemy.Name}: у ресурса {Enemy.Def!.Id} не задана AreaScene, удар по площади выключен.");
    }

    public override bool CanStart(float distanceToTarget)
        => _area?.AreaScene != null && base.CanStart(distanceToTarget);

    protected override void OnActiveStarted()
    {
        // Машина проверяет цель в начале кадра; здесь — на случай, если её удалили внутри кадра.
        if (_area?.AreaScene == null || !Enemy.HasLiveTarget)
            return;

        var strike = _area.AreaScene.Instantiate<AreaStrike>();
        // Сначала в мир, потом Launch: Launch до добавления в дерево — ошибка. Удар лежит не во враге,
        // поэтому переживёт его смерть и не поедет вместе с ним.
        Enemy.AddToWorld(strike);

        Vector3 point = Enemy.Target!.GlobalPosition;
        point.Y = 0f; // круг лежит на полу (пол на высоте 0)
        strike.Launch(new AreaStrikeLaunch
        {
            Position = point,
            Radius = _area.AreaRadius,
            Delay = _area.AreaDelay,
            Damage = _area.AreaDamage,
            WeaponType = WeaponType.Magic, // урон усиливает Интеллект врага
            TargetHurtboxMask = Layers.HeroHurtbox,
            AttackerStats = Enemy.Stats,
        });

        _lastStrike = strike;
        StrikesPlaced++;
    }
}
