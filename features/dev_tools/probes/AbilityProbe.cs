using System.Reflection;
using Game.Abilities;
using Game.Core.Abilities;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Проба сценариев способностей в checks/abilities/: эффекты способностей, их числа, предложения карточек,
/// модификаторы и замедления. GDScript не видит типов C# без <c>[GlobalClass]</c> и объектов Core, поэтому
/// сценарий спрашивает их через этот узел. Ни в одной сцене не стоит, сценарий создаёт его сам.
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
    /// Открытое число эффекта по имени свойства (Damage, Radius, Amount, SlowDuration). Отражение читает свойство
    /// по строке во время работы; в C++ так можно только с самописной таблицей полей.
    /// </summary>
    public float Number(RunAbilitiesController abilities, string id, string property)
    {
        object? effect = abilities.GetEffect(id);
        PropertyInfo? prop = effect?.GetType().GetProperty(property);
        return prop?.GetValue(effect) is float f ? f : float.NaN;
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

    public void WatchKills(Game.Run.RunController run) =>
        run.CombatEvents.EnemyKilled += (id, _) => { Kills++; LastKilledId = id; };
}
