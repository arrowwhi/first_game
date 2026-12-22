using System.Collections.Generic;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект цепной молнии (<see cref="ChainLightningDef"/>). Слушает обычные атаки посоха в руках героя:
/// наводящийся снаряд (<see cref="RunCombatEvents.ProjectileLaunched"/>) — цепь от его цели; удар по площади
/// (<see cref="RunCombatEvents.StrikePlaced"/>) — одна цепь от первой задетой цели, мимо врагов внутри круга удара.
/// Цепь: до Jumps перескоков к ближайшей живой цели в радиусе Radius от предыдущей, каждый враг — не больше одного
/// раза за цепь, урон перескока — DamageFactor × урон первого попадания, прямо в зону получения урона (без брони,
/// неблокируемый). Урон цепи идёт не через оружие, поэтому новой цепи (и отбрасывания) не запускает.
/// </summary>
/// <remarks>
/// Сама цепь считается отложенным вызовом (CallDeferred), а не в обработчике попадания: попадание приходит из
/// рассылки сигналов физики, а поиск целей — запрос к физике, его надёжнее делать вне рассылки.
/// </remarks>
public sealed class ChainLightningEffect : WeaponAbilityEffect
{
    // Сколько зон получения урона берёт запрос поиска. Целей рядом — десятки.
    private const int MaxSeekResults = 32;
    // Высота линии молнии над точкой зоны получения урона (зона врага стоит в его ногах), м.
    private const float BoltHeight = 1.1f;

    private readonly ChainLightningDef _def;

    public ChainLightningEffect(ChainLightningDef def)
        : base(def)
    {
        _def = def;
    }

    /// <summary>Сколько цепей запущено за заход. Для проверок.</summary>
    public int ChainCount { get; private set; }

    /// <summary>Сколько перескоков (ударов цепи) было за заход. Для проверок.</summary>
    public int JumpCount { get; private set; }

    protected override void OnAttached()
    {
        Context.Events.ProjectileLaunched += OnProjectileLaunched;
        Context.Events.StrikePlaced += OnStrikePlaced;
    }

    protected override void OnDetached()
    {
        Context.Events.ProjectileLaunched -= OnProjectileLaunched;
        Context.Events.StrikePlaced -= OnStrikePlaced;
    }

    private void OnProjectileLaunched(Weapon weapon, Projectile projectile)
    {
        if (!IsWielded(weapon))
            return;
        // Снаряд живёт меньше эффекта: подписка уходит вместе с ним.
        projectile.Hit += (target, damage, _) => StartChain(weapon, target, damage, null, 0f);
    }

    private void OnStrikePlaced(Weapon weapon, AreaStrike strike)
    {
        if (!IsWielded(weapon))
            return;
        // Одна цепь на удар: только от первой цели. bool в замыкании — общий для всех вызовов этой лямбды,
        // как переменная, захваченная по ссылке в лямбде C++.
        bool started = false;
        strike.Hit += (target, damage, _) =>
        {
            if (started)
                return;
            started = true;
            StartChain(weapon, target, damage, strike.GlobalPosition, strike.Radius);
        };
    }

    // Проверки «в момент события» и запоминание всего, что нужно цепи: к отложенному вызову цель может быть удалена.
    private void StartChain(Weapon weapon, HurtboxComponent first, float damage, Vector3? areaCenter, float areaRadius)
    {
        if (!IsAttached || !IsWielded(weapon) || !GodotObject.IsInstanceValid(first) || damage <= 0f)
            return;
        Vector3 start = first.GlobalPosition;
        float jumpDamage = damage * _def.DamageFactor;
        // Callable.From — обёртка над лямбдой, известная движку; CallDeferred — вызвать в конце кадра.
        Callable.From(() => RunChain(first, start, jumpDamage, areaCenter, areaRadius)).CallDeferred();
    }

    private void RunChain(HurtboxComponent first, Vector3 start, float jumpDamage, Vector3? areaCenter, float areaRadius)
    {
        if (!IsAttached || !GodotObject.IsInstanceValid(Context.Hero) || !Context.Hero.IsInsideTree())
            return;

        ChainCount++;
        var hit = new HashSet<HurtboxComponent> { first };
        Vector3 from = start;
        for (int i = 0; i < _def.Jumps; i++)
        {
            HurtboxComponent? next = FindNext(from, hit, areaCenter, areaRadius);
            if (next == null)
                break;

            hit.Add(next);
            Vector3 to = next.GlobalPosition;
            SpawnBolt(from, to);
            // Неблокируемый удар прямо в зону: враг вспыхивает и оглушается, как от обычного попадания.
            next.TakeHitDetailed(jumpDamage, from, unblockable: true);
            JumpCount++;
            from = to;
        }
    }

    // Ближайшая живая зона врага в радиусе от точки (по горизонтали), не поражённая этой цепью и не внутри круга удара.
    private HurtboxComponent? FindNext(Vector3 from, HashSet<HurtboxComponent> hit, Vector3? areaCenter, float areaRadius)
    {
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = Mathf.Max(_def.Radius, 0.01f) },
            Transform = new Transform3D(Basis.Identity, from),
            CollisionMask = Layers.EnemyHurtbox,
            CollideWithAreas = true,
            CollideWithBodies = false,
        };
        var results = Context.Hero.GetWorld3D().DirectSpaceState.IntersectShape(query, MaxSeekResults);

        HurtboxComponent? best = null;
        float bestDistance = float.MaxValue;
        foreach (Godot.Collections.Dictionary result in results)
        {
            if (result["collider"].AsGodotObject() is not HurtboxComponent hurtbox || !GodotObject.IsInstanceValid(hurtbox)
                || !hurtbox.IsInsideTree() || !hurtbox.Monitorable || hit.Contains(hurtbox))
                continue;
            if (areaCenter is Vector3 center && Flat(hurtbox.GlobalPosition - center).Length() <= areaRadius)
                continue;

            float distance = Flat(hurtbox.GlobalPosition - from).Length();
            if (distance > _def.Radius || distance >= bestDistance)
                continue;
            best = hurtbox;
            bestDistance = distance;
        }
        return best;
    }

    private static Vector3 Flat(Vector3 v) => new(v.X, 0f, v.Z);

    private void SpawnBolt(Vector3 from, Vector3 to)
    {
        if (_def.BoltScene == null)
            return;
        var bolt = _def.BoltScene.Instantiate<ChainLightningBolt>();
        Context.ProjectileParent.AddChild(bolt);
        bolt.Setup(from + Vector3.Up * BoltHeight, to + Vector3.Up * BoltHeight);
    }
}
