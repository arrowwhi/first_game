using System.Reflection;
using Game.Abilities;
using Game.Core.Abilities;
using Game.Core.Stats;
using Game.Enemies;
using Game.Run;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Проба сценариев способностей в checks/abilities/: эффекты способностей, их числа, предложения карточек,
/// модификаторы, замедления, а также события боя, снаряды и отбрасывание способностей оружия. GDScript не видит
/// типов C# без <c>[GlobalClass]</c> и объектов Core, поэтому сценарий
/// спрашивает их через этот узел. Ни в одной сцене не стоит, сценарий создаёт его сам.
/// </summary>
public partial class AbilityProbe : Node
{
    public string EffectType(RunAbilitiesController abilities, string id) => abilities.GetEffect(id)?.GetType().Name ?? "";

    public bool EffectAttached(RunAbilitiesController abilities, string id) => abilities.GetEffect(id)?.IsAttached ?? false;

    public float Factor(RunAbilitiesController abilities, string id, int param) =>
        abilities.GetEffect(id) is ActiveAbilityEffect a ? a.Factor((ActiveParam)param) : -1f;

    public int UpgradeEntries(RunAbilitiesController abilities, string id) =>
        abilities.GetEffect(id) is ActiveAbilityEffect a ? a.Upgrades.Count : -1;

    public float ManaCost(RunAbilitiesController abilities, string id) =>
        abilities.GetEffect(id) is ActiveAbilityEffect a ? a.ManaCost : -1f;

    public float Cooldown(RunAbilitiesController abilities, string id) =>
        abilities.GetEffect(id) is ActiveAbilityEffect a ? a.Cooldown : -1f;

    /// <summary>
    /// Открытое число эффекта по имени свойства (Damage, Radius, Amount, SlowDuration, Bounces). Отражение читает свойство
    /// по строке во время работы; в C++ так можно только с самописной таблицей полей.
    /// </summary>
    public float Number(RunAbilitiesController abilities, string id, string property)
    {
        object? effect = abilities.GetEffect(id);
        PropertyInfo? prop = effect?.GetType().GetProperty(property);
        // switch по типу значения: как dynamic_cast по очереди к float и int.
        return prop?.GetValue(effect) switch
        {
            float f => f,
            int i => i,
            _ => float.NaN,
        };
    }

    /// <summary>Применить эффект напрямую, мимо маны и перезарядки контроллера: проверка повторного наложения.</summary>
    public bool ActivateDirect(RunAbilitiesController abilities, string id)
    {
        if (abilities.GetEffect(id) is not ActiveAbilityEffect a || !a.CanActivate())
            return false;
        a.Activate();
        return true;
    }

    public Godot.Collections.Array<string> RegularOfferIds(RunAbilitiesController abilities)
    {
        var ids = new Godot.Collections.Array<string>();
        foreach (AbilityDef def in abilities.RollRegularOffer())
            ids.Add(def.Id);
        return ids;
    }

    public Godot.Collections.Array<string> ActiveOfferIds(RunAbilitiesController abilities)
    {
        var ids = new Godot.Collections.Array<string>();
        foreach (AbilityDef def in abilities.RollActiveOffer())
            ids.Add(def.Id);
        return ids;
    }

    /// <summary>Плоская прибавка к характеристике; источник — сама проба, снимается <see cref="RemoveMine"/>.</summary>
    public void AddFlat(StatsComponent stats, int statId, float value) =>
        stats.Block.AddModifier(new Modifier((StatId)statId, ModifierKind.Flat, value, this));

    public int RemoveMine(StatsComponent stats) => stats.Block.RemoveBySource(this);

    public int RemoveBySource(StatsComponent stats, GodotObject source) => stats.Block.RemoveBySource(source);

    /// <summary>Снять модификаторы способности: их источник — эффект способности. -1, если эффекта нет.</summary>
    public int RemoveByAbility(StatsComponent stats, RunAbilitiesController abilities, string id)
    {
        AbilityEffect? effect = abilities.GetEffect(id);
        return effect == null ? -1 : stats.Block.RemoveBySource(effect);
    }

    public int SlowCount(StatsComponent stats)
    {
        int n = 0;
        foreach (Node child in stats.GetChildren())
        {
            if (child is SlowStatus s && !s.IsQueuedForDeletion())
                n++;
        }
        return n;
    }

    /// <summary>Сумма долей MoveSpeed от замедлений и наибольший остаток времени.</summary>
    public Godot.Collections.Array<float> SlowInfo(StatsComponent stats)
    {
        float sum = 0f, left = 0f;
        foreach (Node child in stats.GetChildren())
        {
            if (child is SlowStatus s && !s.IsQueuedForDeletion())
            {
                sum += s.Percent;
                left = Mathf.Max(left, s.TimeLeft);
            }
        }
        return new Godot.Collections.Array<float> { sum, left };
    }

    /// <summary>Сколько раз пришло «при убийстве» (<c>RunCombatEvents.EnemyKilled</c>) и с каким Id последнее.</summary>
    public int Kills;
    public string LastKilledId = "";

    public void WatchKills(RunController run) =>
        run.CombatEvents.EnemyKilled += (id, _) => { Kills++; LastKilledId = id; };

    // ---- Способности оружия (шаг 8, пачка 2): события боя, отбрасывание, снаряды, цепная молния. ----

    /// <summary>События боя владельца: заход (<see cref="RunController"/>) или тестовая сцена способностей.</summary>
    public static RunCombatEvents EventsOf(Node owner) => owner switch
    {
        RunController run => run.CombatEvents,
        AbilityTest test => test.Events,
        _ => throw new System.ArgumentException($"У узла {owner.Name} нет событий боя"),
    };

    public void RaiseBlocked(Node owner, float absorbed, Vector3 position, StatsComponent? attacker) =>
        EventsOf(owner).RaiseBlocked(absorbed, position, attacker, null);

    public bool CanKnockBack(Enemy enemy) => KnockbackEffect.CanKnockBack(enemy);

    public string StateName(Enemy enemy) => enemy.StateMachine.Current?.GetType().Name ?? "";

    public string StateNodeName(Enemy enemy) => enemy.StateMachine.Current?.Name ?? "";

    public int KnockbackCount(Enemy enemy)
    {
        int n = 0;
        foreach (Node child in enemy.GetChildren())
        {
            if (child is KnockbackStatus k && !k.IsQueuedForDeletion())
                n++;
        }
        return n;
    }

    public float KnockbackTimeLeft(Enemy enemy)
    {
        foreach (Node child in enemy.GetChildren())
        {
            if (child is KnockbackStatus k && !k.IsQueuedForDeletion())
                return k.TimeLeft;
        }
        return 0f;
    }

    /// <summary>Счётчики событий боя после <see cref="Watch"/>.</summary>
    public int WeaponHits;
    public int Launched;
    public int Strikes;
    public int Blocks;
    public float LastBlocked;
    public bool LastBlockAttackerKnown;
    public int LastBlockWeaponType = -1;

    public void Watch(Node owner)
    {
        RunCombatEvents events = EventsOf(owner);
        events.WeaponHit += (_, _, _, _) => WeaponHits++;
        events.ProjectileLaunched += (_, _) => Launched++;
        events.StrikePlaced += (_, _) => Strikes++;
        events.Blocked += (absorbed, _, attacker, type) =>
        {
            Blocks++;
            LastBlocked = absorbed;
            LastBlockAttackerKnown = attacker != null;
            LastBlockWeaponType = type is { } t ? (int)t : 0;
        };
    }

    public int Shots;
    public float LastStrikeRadius;

    public void WatchShots(Node owner)
    {
        RunCombatEvents events = EventsOf(owner);
        events.ShotFired += (_, _) => Shots++;
        events.StrikePlaced += (_, strike) => LastStrikeRadius = strike.Radius;
    }

    /// <summary>
    /// Снаряды, выпущенные после <see cref="TrackProjectiles"/>: пробивание и рикошет сразу после запуска,
    /// число попаданий, пути задетых зон урона (`GetPath()`, через `;`) и кадры попаданий. Индекс в массивах — порядковый номер снаряда.
    /// </summary>
    public Godot.Collections.Array<int> ProjPierce = new();
    public Godot.Collections.Array<int> ProjRicochet = new();
    public Godot.Collections.Array<int> ProjHits = new();
    public Godot.Collections.Array<string> ProjTargets = new();
    public Godot.Collections.Array<string> ProjType = new();
    public Godot.Collections.Array<string> ProjHitFrames = new();
    public Godot.Collections.Array<Vector3> ProjDir = new();
    public Godot.Collections.Array<Vector3> ProjOrigin = new();

    public void TrackProjectiles(Node owner)
    {
        RunCombatEvents events = EventsOf(owner);
        events.ProjectileLaunched += (weapon, projectile) =>
        {
            int index = ProjHits.Count;
            ProjPierce.Add(-1);
            ProjRicochet.Add(-1);
            // Эффекты способностей подписаны позже пробы: числа снаряда читаются после всех обработчиков события.
            Callable.From(() =>
            {
                if (IsInstanceValid(projectile))
                {
                    ProjPierce[index] = projectile.PierceLeft;
                    ProjRicochet[index] = projectile.RicochetLeft;
                }
            }).CallDeferred();
            ProjHits.Add(0);
            ProjTargets.Add("");
            ProjHitFrames.Add("");
            ProjType.Add(projectile.GetType().Name);
            ProjDir.Add(projectile.Direction);
            ProjOrigin.Add(projectile.GlobalPosition);
            projectile.Hit += (target, _, _) =>
            {
                ProjHits[index] = ProjHits[index] + 1;
                ProjTargets[index] = ProjTargets[index] + target.GetPath() + ";";
                ProjHitFrames[index] = ProjHitFrames[index] + Engine.GetPhysicsFrames() + ";";
            };
        };
    }

    public Godot.Collections.Array<Vector3> LaunchedDirections() => ProjDir;

    public Godot.Collections.Array<Vector3> LaunchedOrigins() => ProjOrigin;

    public void ResetProjectiles()
    {
        ProjDir.Clear();
        ProjOrigin.Clear();
        ProjPierce.Clear();
        ProjRicochet.Clear();
        ProjHits.Clear();
        ProjTargets.Clear();
        ProjHitFrames.Clear();
        ProjType.Clear();
    }

    public int BoltCount(Node parent)
    {
        int n = 0;
        foreach (Node child in parent.FindChildren("*", "", true, false))
        {
            if (child is ChainLightningBolt b && !b.IsQueuedForDeletion())
                n++;
        }
        return n;
    }

    public float MaxBoltLength(Node parent)
    {
        float m = 0f;
        foreach (Node child in parent.GetChildren())
        {
            if (child is ChainLightningBolt b && !b.IsQueuedForDeletion())
                m = Mathf.Max(m, b.Length);
        }
        return m;
    }

    /// <summary>Ближайшая точка навигационной сетки к позиции узла (по карте его мира).</summary>
    public Vector3 ClosestNavPoint(Node3D node) =>
        NavigationServer3D.MapGetClosestPoint(node.GetWorld3D().NavigationMap, node.GlobalPosition);
}
