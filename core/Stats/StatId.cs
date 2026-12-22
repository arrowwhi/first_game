namespace Game.Core.Stats;

/// <summary>
/// Все характеристики существа. Числа явные: в .tres и сохранениях хранится число,
/// поэтому значения не переставлять и не переиспользовать.
/// </summary>
public enum StatId
{
    // Основные: их раскладывает игрок, от них считаются производные.
    Strength = 1,
    Agility = 2,
    Intelligence = 3,
    Endurance = 4,

    // Производные начинаются с 10: их напрямую меняют предметы и способности.
    MaxHealth = 10,
    HealthRegen = 11,
    MaxMana = 12,
    ManaRegen = 13,
    Armor = 14,
    MoveSpeed = 15,
    AttackSpeed = 16,
    CritChance = 17,

    /// <summary>Доля прибавки к урону оружия ближнего боя: 0,25 = +25%.</summary>
    MeleePower = 18,

    /// <summary>Доля прибавки к урону дальнобойного оружия: 0,25 = +25%.</summary>
    RangedPower = 19,

    /// <summary>Доля прибавки к урону магического оружия: 0,25 = +25%.</summary>
    MagicPower = 20,

    ShieldDurability = 21,
    ExtraLives = 22,

    /// <summary>
    /// Доля прибавки к итоговому урону любого оружия: 1 = ×2 («двойной урон», DESIGN.md 8). База 0: без модификаторов
    /// урон прежний. Отдельная ступень формулы после крита, до брони цели (<c>DamageCalculator</c>).
    /// </summary>
    DamageBonus = 23,

    /// <summary>
    /// Предел поглощения барьера мага (DESIGN.md, 6.6): сколько урона он примет за одно поднятие. Читается в момент
    /// поднятия; барьер, уже поднятый, от смены характеристики не меняется.
    /// </summary>
    BarrierCapacity = 24,
}

/// <summary>Вопросы к <see cref="StatId"/>: основная или производная.</summary>
public static class StatIdExtensions
{
    // Метод-расширение: пишется id.IsPrimary(), а на деле это вызов статической функции IsPrimary(id).
    // В C++ так дописать метод к чужому типу (тем более к enum) нельзя.
    public static bool IsPrimary(this StatId id) => id is >= StatId.Strength and <= StatId.Endurance;

    public static bool IsDerived(this StatId id) => Enum.IsDefined(id) && !id.IsPrimary();
}
