namespace Game.Core.Combat;

/// <summary>Тип оружия: от него зависит, какая характеристика усиливает урон. Числа явные, не переставлять.</summary>
public enum WeaponType
{
    /// <summary>Ближний бой, усиливает MeleePower (Сила).</summary>
    Melee = 1,

    /// <summary>Дальнобойное, усиливает RangedPower (Ловкость).</summary>
    Ranged = 2,

    /// <summary>Магическое, усиливает MagicPower (Интеллект).</summary>
    Magic = 3,
}
