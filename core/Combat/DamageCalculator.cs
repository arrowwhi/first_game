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
    /// 2) критический удар: rng.NextDouble() &lt; CritChance или <paramref name="alwaysCritical"/> → × CritMultiplier;
    /// 3) итоговый множитель атакующего: × (1 + DamageBonus), не меньше нуля; при DamageBonus = 0 урон не меняется;
    /// 4) броня цели: × ArmorConstant / (ArmorConstant + Armor), отрицательная броня считается нулём;
    /// 5) итог не меньше нуля.
    /// </summary>
    /// <param name="alwaysCritical">Удар критический при любом шансе («На краю»).</param>
    /// <remarks>Из <paramref name="rng"/> берётся ровно одно число на каждый вызов, даже при шансе 0 или 1.</remarks>
    public static DamageResult Calculate(
        float weaponDamage,
        WeaponType weaponType,
        StatBlock attacker,
        StatBlock target,
        CombatRules rules,
        Random rng,
        bool alwaysCritical = false)
    {
        float amount = weaponDamage * (1f + attacker.Get(PowerStat(weaponType)));

        bool isCritical = rng.NextDouble() < attacker.Get(StatId.CritChance) || alwaysCritical;
        if (isCritical)
            amount *= rules.CritMultiplier;

        // Отдельная ступень, а не прибавка к Power: «двойной урон» удваивает удар при любой силе типа.
        amount *= MathF.Max(0f, 1f + attacker.Get(StatId.DamageBonus));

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
