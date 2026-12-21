using Game.Core.Stats;

namespace Game.Core.Combat;

/// <summary>Итог одного удара: сколько снять здоровья и был ли удар критическим.</summary>
// record struct — запись-значение: копируется целиком и не живёт в куче, как обычная struct в C++.
public readonly record struct DamageResult(float Amount, bool IsCritical);

/// <summary>Формула урона: оружие, характеристика атакующего, критический удар, броня цели.</summary>
public static class DamageCalculator
{
    /// <summary>
    /// Порядок расчёта:
    /// 1) урон оружия × (1 + Power нужного типа у атакующего);
    /// 2) критический удар: rng.NextDouble() &lt; CritChance → × CritMultiplier;
    /// 3) броня цели: × ArmorConstant / (ArmorConstant + Armor), отрицательная броня считается нулём;
    /// 4) итог не меньше нуля.
    /// </summary>
    /// <remarks>Из <paramref name="rng"/> берётся ровно одно число на каждый вызов, даже при шансе 0 или 1.</remarks>
    public static DamageResult Calculate(
        float weaponDamage,
        WeaponType weaponType,
        StatBlock attacker,
        StatBlock target,
        CombatRules rules,
        Random rng)
    {
        float amount = weaponDamage * (1f + attacker.Get(PowerStat(weaponType)));

        bool isCritical = rng.NextDouble() < attacker.Get(StatId.CritChance);
        if (isCritical)
            amount *= rules.CritMultiplier;

        float armor = MathF.Max(0f, target.Get(StatId.Armor));
        amount *= rules.ArmorConstant / (rules.ArmorConstant + armor);

        return new DamageResult(MathF.Max(0f, amount), isCritical);
    }

    /// <summary>Какая характеристика усиливает оружие этого типа.</summary>
    public static StatId PowerStat(WeaponType weaponType) => weaponType switch
    {
        // switch-выражение: как switch в C++, но само возвращает значение; _ — ветка default.
        WeaponType.Melee => StatId.MeleePower,
        WeaponType.Ranged => StatId.RangedPower,
        WeaponType.Magic => StatId.MagicPower,
        _ => throw new ArgumentOutOfRangeException(nameof(weaponType), weaponType, "Неизвестный тип оружия."),
    };
}
