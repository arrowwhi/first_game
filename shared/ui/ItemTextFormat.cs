using System;
using System.Globalization;
using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Shared;

/// <summary>
/// Все тексты интерфейса о предметах и характеристиках в одном месте: русские названия характеристик, типов предметов,
/// мест экипировки, редкостей и главных свойств, буква-заглушка вместо значка и запись чисел.
/// Названия баз и бонусов здесь нет: они лежат в данных (<c>DisplayName</c>) и приходят через <see cref="IItemTextSource"/>.
/// <para>
/// Запись чисел: десятичная запятая, один знак после неё, без хвостовых нулей («12,5», «3»). Доли показываются
/// процентами: бонус вида <see cref="ModifierKind.Percent"/> (0,05 → «+5 %») и прибавка к характеристике-доле
/// (скорость атаки, шанс крита, усиления урона; прибавка 0,03 к шансу крита → «+3 %»). Минус — знак «−».
/// </para>
/// </summary>
// static class — набор функций без состояния, как функции в namespace C++.
public static class ItemTextFormat
{
    /// <summary>Неразрывный пробел перед «%» и единицами: число не отрывается от знака при переносе строки.</summary>
    private const string Nbsp = "\u00A0";

    private const string Minus = "\u2212";

    /// <summary>Русское название характеристики («Сила», «Шанс крита»).</summary>
    public static string StatName(StatId stat) => stat switch
    {
        StatId.Strength => "Сила",
        StatId.Agility => "Ловкость",
        StatId.Intelligence => "Интеллект",
        StatId.Endurance => "Выносливость",
        StatId.MaxHealth => "Здоровье",
        StatId.HealthRegen => "Восстановление здоровья",
        StatId.MaxMana => "Мана",
        StatId.ManaRegen => "Восстановление маны",
        StatId.Armor => "Броня",
        StatId.MoveSpeed => "Скорость бега",
        StatId.AttackSpeed => "Скорость атаки",
        StatId.CritChance => "Шанс крита",
        StatId.MeleePower => "Урон ближнего боя",
        StatId.RangedPower => "Урон дальнего боя",
        StatId.MagicPower => "Урон магии",
        StatId.ShieldDurability => "Прочность щита",
        StatId.BarrierCapacity => "Прочность барьера",
        StatId.ExtraLives => "Доп. жизни",
        StatId.DamageBonus => "Бонус к урону",
        _ => stat.ToString(),
    };

    /// <summary>Тип предмета («Оружие», «Шлем»).</summary>
    public static string SlotName(ItemSlot slot) => slot switch
    {
        ItemSlot.Weapon => "Оружие",
        ItemSlot.Shield => "Щит",
        ItemSlot.Helmet => "Шлем",
        ItemSlot.Chest => "Нагрудник",
        ItemSlot.Boots => "Сапоги",
        ItemSlot.Amulet => "Амулет",
        _ => slot.ToString(),
    };

    /// <summary>Место экипировки («Оружие 1», «Сапоги»): подпись пустой ячейки снаряжения.</summary>
    public static string EquipSlotName(EquipSlot slot) => slot switch
    {
        EquipSlot.Weapon1 => "Оружие 1",
        EquipSlot.Weapon2 => "Оружие 2",
        EquipSlot.Shield => "Щит",
        EquipSlot.Helmet => "Шлем",
        EquipSlot.Chest => "Нагрудник",
        EquipSlot.Boots => "Сапоги",
        EquipSlot.Amulet => "Амулет",
        _ => slot.ToString(),
    };

    /// <summary>Редкость («Редкий»), в мужском роде, как в DESIGN.md.</summary>
    public static string RarityName(Rarity rarity) => rarity switch
    {
        Rarity.Common => "Обычный",
        Rarity.Uncommon => "Необычный",
        Rarity.Rare => "Редкий",
        Rarity.Epic => "Эпический",
        _ => rarity.ToString(),
    };

    /// <summary>Название главного свойства («Урон», «Угол блока»).</summary>
    public static string PropertyName(ItemProperty property) => property switch
    {
        ItemProperty.Damage => "Урон",
        ItemProperty.AttackSpeed => "Скорость атаки",
        ItemProperty.Range => "Дальность",
        ItemProperty.Armor => "Броня",
        ItemProperty.ShieldDurability => "Прочность",
        ItemProperty.BlockAngle => "Угол блока",
        _ => property.ToString(),
    };

    /// <summary>
    /// Буква-заглушка вместо значка: у оружия по типу (М — ближний бой, Л — лук, П — посох), у остального по типу предмета.
    /// </summary>
    public static string SlotLetter(ItemInstance item) => item.Slot switch
    {
        ItemSlot.Weapon => item.WeaponType switch
        {
            WeaponType.Melee => "М",
            WeaponType.Ranged => "Л",
            WeaponType.Magic => "П",
            _ => "О",
        },
        ItemSlot.Shield => "Щ",
        ItemSlot.Helmet => "Ш",
        ItemSlot.Chest => "Н",
        ItemSlot.Boots => "С",
        ItemSlot.Amulet => "А",
        _ => "?",
    };

    /// <summary>Подпись именного предмета в подсказке и в сообщении о добыче.</summary>
    public const string NamedCaption = "Именной";

    /// <summary>
    /// Название предмета: у именного — его название от поставщика (<see cref="IItemTextSource.NamedName"/>), без него —
    /// Id именного; у обычного — название базы, без него — Id базы.
    /// </summary>
    public static string ItemName(ItemInstance item, IItemTextSource? texts) =>
        item.NamedId is { } namedId
            ? OrId(texts?.NamedName(namedId), namedId)
            : OrId(texts?.BaseName(item.Base.Id), item.Base.Id);

    /// <summary>Название класса героя: от поставщика (<see cref="IItemTextSource.ClassName"/>), без него — имя числа.</summary>
    public static string ClassName(HeroClass heroClass, IItemTextSource? texts) =>
        OrId(texts?.ClassName(heroClass), heroClass.ToString());

    /// <summary>Название бонуса: от поставщика, без него — Id бонуса.</summary>
    public static string AffixName(AffixRoll affix, IItemTextSource? texts) =>
        OrId(texts?.AffixName(affix.AffixId), affix.AffixId);

    /// <summary>Подпись под названием: «Оружие · Редкий · ур. 3».</summary>
    public static string ItemInfo(ItemInstance item) =>
        $"{SlotName(item.Slot)} · {RarityName(item.Rarity)} · ур.{Nbsp}{item.Level}";

    /// <summary>Значение главного свойства без знака: «12,5», «1,5 уд/с», «2 м», «120°».</summary>
    public static string PropertyValue(ItemProperty property, float value) => Number(value) + PropertyUnit(property);

    /// <summary>Разница главного свойства со знаком: «+2,3», «−0,5 уд/с», «0 м».</summary>
    public static string PropertyDelta(ItemProperty property, float delta) => Signed(delta) + PropertyUnit(property);

    /// <summary>Знак разницы главного свойства так, как она будет показана: 1, −1 или 0, если округлилась до нуля.</summary>
    public static int PropertyDeltaSign(float delta) => ShownSign(delta);

    /// <summary>Бонус или разница бонусов со знаком: «+2», «+5 %» (см. правило долей в описании класса).</summary>
    public static string StatBonus(StatId stat, ModifierKind kind, float value)
    {
        (float shown, string unit) = Scale(stat, kind, value);
        return Signed(shown) + unit;
    }

    /// <summary>Знак бонуса так, как он будет показан: 1, −1 или 0, если округлился до нуля.</summary>
    public static int StatBonusSign(StatId stat, ModifierKind kind, float value) => ShownSign(Scale(stat, kind, value).Shown);

    /// <summary>Итог характеристики без знака: «120», доли процентами («5 %», скорость атаки «100 %»).</summary>
    public static string StatTotal(StatId stat, float value)
    {
        (float shown, string unit) = Scale(stat, ModifierKind.Flat, value);
        return Number(shown) + unit;
    }

    /// <summary>Золото с разделением разрядов: «1 250».</summary>
    public static string Gold(int amount) =>
        amount.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", Nbsp);

    /// <summary>Число с одним знаком после запятой, без хвостовых нулей: «12,5», «3».</summary>
    public static string Number(float value)
    {
        float rounded = MathF.Round(value, 1, MidpointRounding.AwayFromZero);
        // −0 после округления (−0,04 → −0) печатается как «-0»: прибавление нуля даёт обычный ноль.
        string text = (rounded + 0f).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');
        return text.Replace("-", Minus);
    }

    /// <summary>Характеристика — доля (1 = 100 %): её прибавки показываются процентами.</summary>
    public static bool IsFractionStat(StatId stat) =>
        stat is StatId.AttackSpeed or StatId.CritChance or StatId.MeleePower or StatId.RangedPower or StatId.MagicPower
            or StatId.DamageBonus;

    private static string PropertyUnit(ItemProperty property) => property switch
    {
        ItemProperty.AttackSpeed => Nbsp + "уд/с",
        ItemProperty.Range => Nbsp + "м",
        ItemProperty.BlockAngle => "°",
        _ => "",
    };

    // Число на экране и его единица: доли умножаются на 100 и получают «%».
    private static (float Shown, string Unit) Scale(StatId stat, ModifierKind kind, float value) =>
        kind == ModifierKind.Percent || IsFractionStat(stat)
            ? (value * 100f, Nbsp + "%")
            : (value, "");

    private static string Signed(float shown) => ShownSign(shown) switch
    {
        > 0 => "+" + Number(shown),
        < 0 => Number(shown), // минус уже напечатан
        _ => "0",
    };

    // Знак по округлённому числу: разница 0,04 показывается как «0», и цвет у неё должен быть нейтральным.
    private static int ShownSign(float shown) => Math.Sign(MathF.Round(shown, 1, MidpointRounding.AwayFromZero));

    private static string OrId(string? name, string id) => string.IsNullOrEmpty(name) ? id : name;
}
