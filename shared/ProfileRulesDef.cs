using System;
using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Progression;
using Godot;

namespace Game.Shared;

/// <summary>
/// Правила профиля героя одним ресурсом: характеристики, уровни, ступени сложности, вместимость рюкзака и магазин
/// (размер ассортимента, веса редкостей, цены).
/// Экземпляр лежит в data/progression/. В Core уходит через <see cref="ToSpec"/> как <see cref="ProfileRules"/>.
/// Читает его автозагрузка <c>Session</c>: из этих правил она создаёт новый профиль (со стартовыми предметами,
/// <see cref="HeroProfile.CreateNew"/>) и восстанавливает сохранение.
/// </summary>
[GlobalClass]
public partial class ProfileRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Правила производных героя. Тот же файл, что у героя в <c>HeroDef.StatRules</c>.</summary>
    [Export] public StatRulesDef? Stats { get; set; }

    [Export] public LevelRulesDef? Levels { get; set; }

    [Export] public DifficultyRulesDef? Difficulty { get; set; }

    /// <summary>Ячеек в рюкзаке. Не меньше 1.</summary>
    [Export] public int BackpackCapacity { get; set; } = Backpack.DefaultCapacity;

    /// <summary>Размер ассортимента и веса редкостей магазина.</summary>
    [Export] public ShopRulesDef? Shop { get; set; }

    /// <summary>Цены магазина.</summary>
    [Export] public PriceRulesDef? Prices { get; set; }

    // Стартовые предметы нового героя: Id баз, а не ссылки на ItemBaseDef — shared/ не видит фичу предметов
    // (CLAUDE.md, правило 2 зависимостей). Базу по Id находит справочник предметов при создании профиля.
    /// <summary>Id базы оружия в первом слоте; пусто — слот пуст.</summary>
    [ExportGroup("Стартовые предметы")]
    [Export] public string StartingWeapon1 { get; set; } = "";

    /// <summary>Id базы оружия во втором слоте; пусто — слот пуст.</summary>
    [Export] public string StartingWeapon2 { get; set; } = "";

    /// <summary>
    /// Id базы стартового щита; пусто — щита нет. DESIGN.md, раздел 5: из защитных инструментов на старте только щит.
    /// </summary>
    [Export] public string StartingShield { get; set; } = "";

    /// <summary>Редкость стартовых предметов. В .tres хранится числом (<see cref="Rarity"/>).</summary>
    [Export] public Rarity StartingRarity { get; set; } = Rarity.Common;

    /// <summary>Уровень стартовых предметов, не меньше 1.</summary>
    [Export] public int StartingItemLevel { get; set; } = 1;

    /// <summary>
    /// Запись для Core. Вложенные ресурсы переводятся своими <c>ToSpec()</c> при каждом вызове.
    /// </summary>
    /// <exception cref="InvalidOperationException">Не задан один из вложенных ресурсов.</exception>
    /// <exception cref="ArgumentException">Неверные числа (из конструкторов Core).</exception>
    public ProfileRules ToSpec()
    {
        if (Stats == null)
            throw new InvalidOperationException($"{ResourcePath}: не задан Stats.");
        if (Levels == null)
            throw new InvalidOperationException($"{ResourcePath}: не задан Levels.");
        if (Difficulty == null)
            throw new InvalidOperationException($"{ResourcePath}: не задан Difficulty.");
        // Магазин в Core необязателен (профили проверок), но у игрового профиля он есть всегда.
        if (Shop == null)
            throw new InvalidOperationException($"{ResourcePath}: не задан Shop.");
        if (Prices == null)
            throw new InvalidOperationException($"{ResourcePath}: не задан Prices.");

        return new ProfileRules(Stats.ToSpec(), Levels.ToSpec(), Difficulty.ToSpec(), BackpackCapacity, StartingItems(),
            Shop.ToSpec(), Prices.ToSpec());
    }

    // Пустой Id — слота нет в списке. Неверная редкость или уровень — исключение конструктора StartingItem.
    private List<StartingItem> StartingItems()
    {
        var items = new List<StartingItem>();
        if (!string.IsNullOrWhiteSpace(StartingWeapon1))
            items.Add(new StartingItem(EquipSlot.Weapon1, StartingWeapon1, StartingRarity, StartingItemLevel));
        if (!string.IsNullOrWhiteSpace(StartingWeapon2))
            items.Add(new StartingItem(EquipSlot.Weapon2, StartingWeapon2, StartingRarity, StartingItemLevel));
        if (!string.IsNullOrWhiteSpace(StartingShield))
            items.Add(new StartingItem(EquipSlot.Shield, StartingShield, StartingRarity, StartingItemLevel));
        return items;
    }
}
