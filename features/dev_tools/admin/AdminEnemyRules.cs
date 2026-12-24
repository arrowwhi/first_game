using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Stats;
using Game.Enemies;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Правила чисел врага для админки. У <see cref="EnemyDef"/> нет <c>ToSpec()</c>, и конструкторы Core его числа
/// не проверяют, а запись врага сразу попадает в следующий заход (<c>CacheMode.Replace</c>). Поэтому здесь:
/// <list type="bullet">
/// <item><see cref="EnemyDef.BuildStatRules"/> строится без исключения, а здоровье по этим правилам больше нуля;</item>
/// <item>по имени поля, у любого наследника, где поле есть: перезарядки (<c>*Cooldown*</c>) больше нуля; время,
/// скорость, урон, дальность, радиус, основные характеристики и броня — не меньше нуля; количества — не меньше
/// нуля; доля здоровья ярости — от 0 до 1;</item>
/// <item>пары: <c>MinRange ≤ PreferredRange ≤ AttackRange</c> (если <c>PreferredRange</c> больше нуля — ноль
/// выключает отход), <c>DashMinRange ≤ DashMaxRange</c>, <c>AttackRange ≤ ProjectileRange</c>.</item>
/// </list>
/// Проверка по имени, а не по типу: новое поле с привычным именем (<c>FooCooldown</c>, <c>BarRange</c>) у нового
/// врага проверится без правки админки.
/// </summary>
public static class AdminEnemyRules
{
    // Части имени, по которым поле считается временем, скоростью, уроном или расстоянием.
    private static readonly string[] NonNegativeParts =
        ["Time", "Duration", "Windup", "Delay", "Recovery", "Interval", "Pause", "Gap",
         "Speed", "Damage", "Range", "Radius"];

    private static readonly string[] NonNegativeNames =
        ["Strength", "Agility", "Intelligence", "Endurance", "Armor"];

    // Пары «меньшее ≤ большее»; проверяются, если оба поля есть у ресурса.
    private static readonly (string Less, string Greater)[] OrderedPairs =
        [("DashMinRange", "DashMaxRange"), ("AttackRange", "ProjectileRange")];

    /// <summary>Ошибки чисел врага; пусто — можно писать.</summary>
    public static List<string> Check(EnemyDef enemy, string label)
    {
        var errors = new List<string>();
        CheckStats(enemy, label, errors);

        var values = new Dictionary<string, Variant>();
        foreach (Godot.Collections.Dictionary property in enemy.GetPropertyList())
        {
            if (!AdminFields.IsDataProperty(property))
                continue;
            string name = property["name"].AsString();
            Variant value = enemy.Get(name);
            if (value.VariantType is not (Variant.Type.Float or Variant.Type.Int))
                continue;
            values[name] = value;
            CheckValue(name, value.AsDouble(), value.VariantType == Variant.Type.Int, label, errors);
        }

        if (values.TryGetValue("PreferredRange", out Variant preferred) && preferred.AsDouble() > 0)
        {
            if (values.TryGetValue("MinRange", out Variant min) && min.AsDouble() > preferred.AsDouble())
                errors.Add(PairError(label, "MinRange", "PreferredRange"));
            if (values.TryGetValue("AttackRange", out Variant attack) && preferred.AsDouble() > attack.AsDouble())
                errors.Add(PairError(label, "PreferredRange", "AttackRange"));
        }

        foreach ((string less, string greater) in OrderedPairs)
        {
            if (values.TryGetValue(less, out Variant a) && values.TryGetValue(greater, out Variant b)
                && a.AsDouble() > b.AsDouble())
                errors.Add(PairError(label, less, greater));
        }

        return errors;
    }

    // Правила характеристик врага так, как их строит Enemy при появлении, и здоровье по ним.
    private static void CheckStats(EnemyDef enemy, string label, List<string> errors)
    {
        if (enemy.StatRules == null)
        {
            errors.Add($"{label}: не задан StatRules — враг не появится.");
            return;
        }

        try
        {
            var block = new StatBlock(enemy.BuildStatRules());
            block.SetBase(StatId.Strength, enemy.Strength);
            block.SetBase(StatId.Agility, enemy.Agility);
            block.SetBase(StatId.Intelligence, enemy.Intelligence);
            block.SetBase(StatId.Endurance, enemy.Endurance);
            float health = block.Get(StatId.MaxHealth);
            if (!(health > 0f))
                errors.Add($"{label}: здоровье по характеристикам {health} — должно быть больше нуля.");
        }
        catch (Exception e)
        {
            // Любое исключение здесь — ошибка данных: без правил характеристик враг не появится.
            errors.Add($"{label}: правила характеристик не строятся: {e.Message}");
        }
    }

    private static void CheckValue(string name, double value, bool isInt, string label, List<string> errors)
    {
        string title = AdminLabels.Property(name);
        if (name.Contains("Cooldown", StringComparison.Ordinal))
        {
            if (!(value > 0))
                errors.Add($"{label}: {title} = {value} — должно быть больше нуля.");
        }
        else if (name.EndsWith("Fraction", StringComparison.Ordinal))
        {
            if (value is < 0 or > 1)
                errors.Add($"{label}: {title} = {value} — должно быть от 0 до 1.");
        }
        else if ((isInt && name.Contains("Count", StringComparison.Ordinal))
                 || NonNegativeNames.Contains(name)
                 || NonNegativeParts.Any(part => name.Contains(part, StringComparison.Ordinal)))
        {
            if (value < 0)
                errors.Add($"{label}: {title} = {value} — не может быть меньше нуля.");
        }
    }

    private static string PairError(string label, string less, string greater) =>
        $"{label}: {AdminLabels.Property(less)} больше, чем {AdminLabels.Property(greater)}.";
}
