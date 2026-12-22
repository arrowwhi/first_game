using System;
using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Progression;
using Godot;

namespace Game.Shared;

/// <summary>
/// Правила профиля героя одним ресурсом: характеристики, уровни, ступени сложности, вместимость рюкзака, классы героя
/// и магазин (размер ассортимента, веса редкостей, цены).
/// Экземпляр лежит в data/progression/. В Core уходит через <see cref="ToSpec"/> как <see cref="ProfileRules"/>.
/// Читает его автозагрузка <c>Session</c>: из этих правил она создаёт новый профиль выбранного класса
/// (со стартовым набором класса, <see cref="HeroProfile.CreateNew"/>) и восстанавливает сохранение.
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

    /// <summary>
    /// Классы героя (DESIGN.md, 6.6) в порядке показа: так их перечисляют выбор класса в меню и переключатель в лагере.
    /// Стартовый набор у каждого класса свой (<see cref="HeroClassDef"/>).
    /// </summary>
    [ExportGroup("Классы")]
    [Export] public Godot.Collections.Array<HeroClassDef> Classes { get; set; } = new();

    /// <summary>
    /// Класс по умолчанию: им открывается сохранение до классов и он же у профиля при прямом запуске сцены без
    /// <c>Session</c>. В .tres хранится числом (<see cref="HeroClass"/>).
    /// </summary>
    [Export] public HeroClass DefaultClass { get; set; } = HeroClass.Warrior;

    /// <summary>Доля своего класса среди классовых предметов добычи и магазина, в [0, 1] (ЧЕРНОВИК: 0,7).</summary>
    [Export] public float OwnClassItemChance { get; set; } = 0.7f;

    /// <summary>Редкость стартовых предметов всех классов. В .tres хранится числом (<see cref="Rarity"/>).</summary>
    [ExportGroup("Стартовые предметы")]
    [Export] public Rarity StartingRarity { get; set; } = Rarity.Common;

    /// <summary>Уровень стартовых предметов всех классов, не меньше 1.</summary>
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

        return new ProfileRules(Stats.ToSpec(), Levels.ToSpec(), Difficulty.ToSpec(), BackpackCapacity, ClassSpecs(),
            DefaultClass, OwnClassItemChance, Shop.ToSpec(), Prices.ToSpec());
    }

    /// <summary>Класс из списка по номеру; <c>null</c> — такого нет. Имя класса для интерфейса берут отсюда.</summary>
    public HeroClassDef? FindClass(HeroClass heroClass)
    {
        foreach (HeroClassDef def in Classes)
        {
            if (def != null && def.Class == heroClass)
                return def;
        }

        return null;
    }

    // Пустой элемент списка — ошибка данных: ProfileRules его не примет.
    private List<HeroClassSpec> ClassSpecs()
    {
        var specs = new List<HeroClassSpec>();
        foreach (HeroClassDef def in Classes)
        {
            if (def == null)
                throw new InvalidOperationException($"{ResourcePath}: пустой элемент в Classes.");
            specs.Add(def.ToSpec(StartingRarity, StartingItemLevel));
        }

        return specs;
    }
}
