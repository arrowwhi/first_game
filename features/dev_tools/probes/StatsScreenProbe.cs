using System;
using System.Linq;
using Game.Camp;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Проба сценариев checks/camp/stats_screen.gd и checks/camp/class_stats.gd: заново считает итоги характеристик
/// по формулам Stat и StatRules, чтобы сравнить их с тем, что показывает <see cref="StatsScreen"/> на тестовой сцене;
/// даёт экрану профиль без классов и читает правило видимости производных для класса из данных.
/// </summary>
public partial class StatsScreenProbe : RefCounted
{
    // Независимый расчёт итогов по формулам Stat и StatRules: старт + применённые + черновик, модификаторы
    // надетых предметов (щит — только когда активен). Возвращает словарь «число StatId → итог».
    public Godot.Collections.Dictionary Expected(StatsScreenTest test)
    {
        var p = test.Profile;
        var flat = Enum.GetValues<StatId>().ToDictionary(s => s, _ => 0f);
        var pct = Enum.GetValues<StatId>().ToDictionary(s => s, _ => 0f);
        foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
        {
            var item = p.Equipment.Get(slot);
            if (item is null || (slot == EquipSlot.Shield && !p.Equipment.IsShieldActive))
                continue;
            foreach (var m in item.Modifiers())
            {
                if (m.Kind == ModifierKind.Flat) flat[m.Stat] += m.Value; else pct[m.Stat] += m.Value;
            }
        }
        var result = new Godot.Collections.Dictionary();
        var totals = new System.Collections.Generic.Dictionary<StatId, float>();
        foreach (StatId s in Enum.GetValues<StatId>().Where(s => s.IsPrimary()))
        {
            float b = p.StartingPrimary(s) + p.HeroLevel.AllocatedTo(s) + test.Screen.PendingTo((int)s);
            totals[s] = (b + flat[s]) * (1f + pct[s]);
        }
        foreach (StatId s in Enum.GetValues<StatId>().Where(s => !s.IsPrimary()))
        {
            var rule = p.Rules.Stats.For(s);
            float b = rule.Base + (rule.Primary is { } pr ? rule.PerPoint * totals[pr] : 0f);
            totals[s] = (b + flat[s]) * (1f + pct[s]);
        }
        foreach (var (s, v) in totals)
            result[(int)s] = v;
        return result;
    }

    public int DerivedCount() => Enum.GetValues<StatId>().Count(s => s.IsDerived());

    /// <summary>
    /// Отдаёт экрану новый профиль по правилам <paramref name="rules"/>, но без классов (<see cref="HeroClassId.None"/>),
    /// как у профиля до классов. Возвращает Id класса профиля (пустая строка).
    /// </summary>
    public string SetupClassless(StatsScreen screen, ProfileRulesDef rules)
    {
        ProfileRules spec = rules.ToSpec();
        var profile = new HeroProfile(new ProfileRules(spec.Stats, spec.Levels, spec.Difficulty, spec.BackpackCapacity));
        screen.Setup(profile);
        return profile.Class;
    }

    /// <summary>
    /// Отдаёт экрану профиль класса <paramref name="heroClass"/> (классы из <paramref name="rules"/>), у которого Сила растит только прочность щита:
    /// основная, все связи которой классу не нужны, — для строки «этому классу ничего не даёт». В данных игры такой
    /// основной нет. Возвращает Id класса профиля.
    /// </summary>
    public string SetupWithStrengthOnlyForShield(StatsScreen screen, ProfileRulesDef rules, string heroClass)
    {
        ProfileRules spec = rules.ToSpec();
        var stats = new StatRules(new System.Collections.Generic.Dictionary<StatId, DerivedStatRule>
        {
            [StatId.ShieldDurability] = new(30f, StatId.Strength, 2f),
        });
        var profile = new HeroProfile(new ProfileRules(stats, spec.Levels, spec.Difficulty, spec.BackpackCapacity,
            spec.Classes, heroClass, spec.OwnClassItemChance));
        screen.Setup(profile);
        return profile.Class;
    }

    /// <summary>
    /// Производные (числа <c>StatId</c>), которые правило видимости показывает классу из ресурса <paramref name="def"/>:
    /// путь «HeroClassDef → ToSpec → ClassStatRelevance», как у лагеря. Для класса, собранного сценарием в памяти.
    /// </summary>
    public int[] ShownDerived(HeroClassDef def)
    {
        HeroClassSpec spec = def.ToSpec(Rarity.Common, 1);
        return Enum.GetValues<StatId>().Where(s => s.IsDerived() && ClassStatRelevance.IsShown(s, spec)).Select(s => (int)s).ToArray();
    }

    public string Format(int stat, float value) => ItemTextFormat.StatTotal((StatId)stat, value);

    public string Name(int stat) => ItemTextFormat.StatName((StatId)stat);

    public int Sign(int stat, float delta) => ItemTextFormat.StatBonusSign((StatId)stat, ModifierKind.Flat, delta);

    public bool ShieldActive(StatsScreenTest test) => test.Profile.Equipment.IsShieldActive;

    public void SetActiveWeapon(StatsScreenTest test, int slot) => test.Profile.Equipment.SetActiveWeapon((EquipSlot)slot);

    public string Equipped(StatsScreenTest test) => string.Join("; ", Enum.GetValues<EquipSlot>()
        .Where(s => test.Profile.Equipment.Get(s) != null)
        .Select(s => $"{s}: {test.Profile.Equipment.Get(s)!.Base.Id} " +
            string.Join(",", test.Profile.Equipment.Get(s)!.Modifiers().Select(m => $"{m.Stat}{(m.Kind == ModifierKind.Flat ? "+" : "%")}{m.Value:0.###}"))));
}
