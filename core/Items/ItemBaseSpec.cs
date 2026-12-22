using Game.Core.Combat;

namespace Game.Core.Items;

/// <summary>
/// База предмета: тип и главное свойство на уровне 1 (DESIGN.md, 6.3, «Генерация предметов»).
/// У оружия — тип оружия, урон, скорость атаки и дальность; у брони (шлем, нагрудник, сапоги) — броня;
/// у щита — прочность и угол блока; у амулета главного свойства нет. Поля чужого типа равны нулю.
/// У оружия и щита есть класс героя (<see cref="HeroClass"/>, DESIGN.md, 6.6), у брони и амулета его нет.
/// Ресурс <c>ItemBaseDef</c> в слое Godot отдаёт эту запись через <c>ToSpec()</c>.
/// </summary>
// record с явным конструктором и свойствами только для чтения, как AbilitySpec: выражение `with { ... }`
// не создаст запись в обход проверок. В C++ это класс с проверкой в конструкторе и одними const-геттерами.
public sealed record ItemBaseSpec
{
    /// <param name="id">Строковый Id базы, у ресурса равен имени файла. Не пустой.</param>
    /// <param name="slot">Тип предмета.</param>
    /// <param name="levelGrowth">
    /// Рост за уровень: число на уровне L равно <c>число × (1 + levelGrowth × (L − 1))</c>.
    /// Конечный, не меньше нуля; 0 — числа от уровня не зависят.
    /// </param>
    /// <param name="weaponType">Тип оружия. Обязателен у оружия, у остальных типов <c>null</c>.</param>
    /// <param name="damage">Урон оружия на уровне 1. У оружия больше нуля, у остальных 0.</param>
    /// <param name="attackSpeed">Ударов в секунду. У оружия больше нуля, у остальных 0.</param>
    /// <param name="range">Дальность атаки в метрах. У оружия больше нуля, у остальных 0.</param>
    /// <param name="armor">Броня на уровне 1. У шлема, нагрудника и сапог не меньше нуля, у остальных 0.</param>
    /// <param name="shieldDurability">Прочность щита на уровне 1. У щита больше нуля, у остальных 0.</param>
    /// <param name="blockAngle">Угол сектора блока в градусах. У щита в (0, 360], у остальных 0.</param>
    /// <param name="heroClass">
    /// Класс героя, который может это надеть. У оружия и щита обязателен (не <see cref="Items.HeroClass.None"/>),
    /// у брони и амулета только <see cref="Items.HeroClass.None"/>.
    /// </param>
    /// <exception cref="ArgumentException">Пустой Id, задано поле чужого типа или класс не подходит к типу.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона или число вне перечисления.</exception>
    public ItemBaseSpec(
        string id,
        ItemSlot slot,
        float levelGrowth,
        WeaponType? weaponType = null,
        float damage = 0f,
        float attackSpeed = 0f,
        float range = 0f,
        float armor = 0f,
        float shieldDurability = 0f,
        float blockAngle = 0f,
        HeroClass heroClass = HeroClass.None)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        // IsDefined отсекает числа вне перечисления: enum в C# такой же «int с именами», как в C++.
        if (!Enum.IsDefined(slot))
            throw new ArgumentOutOfRangeException(nameof(slot), slot, "Неизвестный тип предмета.");
        if (!(levelGrowth >= 0f) || !float.IsFinite(levelGrowth))
            throw new ArgumentOutOfRangeException(nameof(levelGrowth), levelGrowth, "Рост за уровень должен быть конечным и не меньше нуля.");

        bool isWeapon = slot == ItemSlot.Weapon;
        bool isShield = slot == ItemSlot.Shield;

        if (isWeapon)
        {
            if (weaponType is not { } type)
                throw new ArgumentException("У оружия должен быть тип оружия.", nameof(weaponType));
            if (!Enum.IsDefined(type))
                throw new ArgumentOutOfRangeException(nameof(weaponType), weaponType, "Неизвестный тип оружия.");
            RequirePositive(damage, nameof(damage));
            RequirePositive(attackSpeed, nameof(attackSpeed));
            RequirePositive(range, nameof(range));
        }
        else
        {
            if (weaponType is not null)
                throw new ArgumentException($"Тип оружия бывает только у оружия, а это {slot}.", nameof(weaponType));
            RequireZero(damage, slot, nameof(damage));
            RequireZero(attackSpeed, slot, nameof(attackSpeed));
            RequireZero(range, slot, nameof(range));
        }

        if (slot.IsArmor())
        {
            if (!(armor >= 0f) || !float.IsFinite(armor))
                throw new ArgumentOutOfRangeException(nameof(armor), armor, "Броня должна быть конечной и не меньше нуля.");
        }
        else
        {
            RequireZero(armor, slot, nameof(armor));
        }

        if (isShield)
        {
            RequirePositive(shieldDurability, nameof(shieldDurability));
            if (!(blockAngle > 0f && blockAngle <= 360f))
                throw new ArgumentOutOfRangeException(nameof(blockAngle), blockAngle, "Угол блока должен быть в (0, 360].");
        }
        else
        {
            RequireZero(shieldDurability, slot, nameof(shieldDurability));
            RequireZero(blockAngle, slot, nameof(blockAngle));
        }

        if (!Enum.IsDefined(heroClass))
            throw new ArgumentOutOfRangeException(nameof(heroClass), heroClass, "Неизвестный класс героя.");
        if (slot.HasHeroClass() && heroClass == HeroClass.None)
            throw new ArgumentException($"У типа {slot} должен быть класс героя.", nameof(heroClass));
        if (!slot.HasHeroClass() && heroClass != HeroClass.None)
            throw new ArgumentException($"Класс героя бывает только у оружия и щита, а это {slot}.", nameof(heroClass));

        Id = id;
        Slot = slot;
        HeroClass = heroClass;
        LevelGrowth = levelGrowth;
        WeaponType = weaponType;
        Damage = damage;
        AttackSpeed = attackSpeed;
        Range = range;
        Armor = armor;
        ShieldDurability = shieldDurability;
        BlockAngle = blockAngle;
    }

    public string Id { get; }

    public ItemSlot Slot { get; }

    /// <summary>Класс героя, который может надеть предмет этой базы; <see cref="Items.HeroClass.None"/> — любой (броня, амулет).</summary>
    // Свойство названо как его тип, как HeroLevel у HeroProfile: C# это разрешает («Color Color»).
    public HeroClass HeroClass { get; }

    /// <summary>Доля роста за каждый уровень сверх первого: 0,1 = +10% к числу за уровень.</summary>
    public float LevelGrowth { get; }

    /// <summary>Тип оружия; <c>null</c> у всего, что не оружие.</summary>
    // WeaponType? у значимого типа — значение, которого может не быть, как std::optional<WeaponType>.
    public WeaponType? WeaponType { get; }

    /// <summary>Урон на уровне 1. Растёт с уровнем.</summary>
    public float Damage { get; }

    /// <summary>Ударов в секунду. От уровня не зависит.</summary>
    public float AttackSpeed { get; }

    /// <summary>Дальность атаки в метрах. От уровня не зависит.</summary>
    public float Range { get; }

    /// <summary>Броня на уровне 1. Растёт с уровнем.</summary>
    public float Armor { get; }

    /// <summary>Прочность щита на уровне 1. Растёт с уровнем.</summary>
    public float ShieldDurability { get; }

    /// <summary>Угол сектора блока в градусах. От уровня не зависит.</summary>
    public float BlockAngle { get; }

    /// <summary>
    /// Число с уровня 1 на уровень <paramref name="level"/>: <c>value × (1 + LevelGrowth × (level − 1))</c>.
    /// По этой же формуле растут значения бонусов предмета этой базы.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1.</exception>
    public float AtLevel(float value, int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        return value * (1f + LevelGrowth * (level - 1));
    }

    // NaN не больше нуля, поэтому его ловит первая проверка; бесконечность — вторая.
    private static void RequirePositive(float value, string paramName)
    {
        if (!(value > 0f) || !float.IsFinite(value))
            throw new ArgumentOutOfRangeException(paramName, value, "Число должно быть конечным и больше нуля.");
    }

    private static void RequireZero(float value, ItemSlot slot, string paramName)
    {
        if (value != 0f)
            throw new ArgumentException($"У типа {slot} поле {paramName} должно быть 0.", paramName);
    }
}
