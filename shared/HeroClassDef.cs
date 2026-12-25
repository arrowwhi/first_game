using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Godot;

namespace Game.Shared;

/// <summary>
/// Класс героя (DESIGN.md, 6.6): Id, имя для интерфейса, слот щита, стартовое оружие, стартовая база основных
/// характеристик, приём на ПКМ, модель героя и дерево талантов. Экземпляры лежат
/// в data/classes/, список классов — в <see cref="ProfileRulesDef.Classes"/>. В Core уходит через <see cref="ToSpec"/>
/// как <see cref="HeroClassSpec"/>. Во время игры только читается.
/// Перечисления классов в коде нет: новый класс — новый файл и строка в списке.
/// <para>
/// Стартовые предметы заданы Id баз, а не ссылками на ItemBaseDef: shared/ не видит фичу предметов
/// (CLAUDE.md, правило 2 зависимостей). Базу по Id находит справочник предметов при выдаче набора.
/// Редкость и уровень набора общие для всех классов и лежат в <see cref="ProfileRulesDef"/>.
/// </para>
/// </summary>
[GlobalClass]
public partial class HeroClassDef : Resource
{
    /// <summary>
    /// Имя файла .tres без расширения. По нему класс и определяется: его пишут база предмета
    /// (<c>ItemBaseDef.HeroClass</c>) и сохранение, поэтому после появления сохранений Id не меняется.
    /// </summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Название для интерфейса («Воин»). Пустое — интерфейс покажет Id.</summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>Есть ли у класса слот щита (у воина есть).</summary>
    [Export] public bool HasShieldSlot { get; set; }

    /// <summary>Id базы стартового оружия в первом месте; пусто — места нет в наборе.</summary>
    [ExportGroup("Стартовые предметы")]
    [Export] public string StartingWeapon1 { get; set; } = "";

    /// <summary>Id базы стартового оружия во втором месте; пусто — места нет в наборе.</summary>
    [Export] public string StartingWeapon2 { get; set; } = "";

    /// <summary>Id базы стартового щита; пусто — без щита. Щит бывает только у класса со слотом щита.</summary>
    [Export] public string StartingShield { get; set; } = "";

    /// <summary>
    /// Приём на ПКМ (data/moves/): блок щитом, перекат, барьер. Пусто — ПКМ ничего не делает. Какой узел героя
    /// работает, решает тип ресурса (<see cref="HeroMoveDef"/>), а не Id класса.
    /// </summary>
    [ExportGroup("Приём на ПКМ")]
    [Export] public HeroMoveDef? SecondaryMove { get; set; }

    /// <summary>
    /// Модель героя этого класса: сцена-обёртка из features/player/models/ (корень — HeroModel, наследует .glb KayKit
    /// со скрытыми пропами). Ставит её корень захода (Hero.SetupModel). Пусто — модель из hero.tscn (рыцарь).
    /// Новому классу модель задаётся здесь, без кода; скелет модели должен быть скелетом персонажей KayKit.
    /// </summary>
    [ExportGroup("Внешний вид")]
    [Export] public PackedScene? Model { get; set; }

    // Стартовая база основных характеристик класса до раскладки очков (шаг 13): у каждого класса 10 в главной.
    // Общая база из level_rules.tres остаётся только профилю без классов и герою без профиля.
    /// <summary>Стартовая Сила класса (у воина 10).</summary>
    [ExportGroup("Стартовые характеристики")]
    [Export] public float BaseStrength { get; set; }

    /// <summary>Стартовая Ловкость класса (у лучника 10).</summary>
    [Export] public float BaseAgility { get; set; }

    /// <summary>Стартовый Интеллект класса (у мага 10).</summary>
    [Export] public float BaseIntelligence { get; set; }

    /// <summary>Стартовая Выносливость класса.</summary>
    [Export] public float BaseEndurance { get; set; }

    /// <summary>
    /// Дерево талантов класса (DESIGN.md, 6.7; data/talents/). Пусто — дерева у класса нет, очки талантов ему не нужны.
    /// </summary>
    [ExportGroup("Таланты")]
    [Export] public TalentTreeDef? Talents { get; set; }

    /// <summary>Имя для интерфейса: <see cref="DisplayName"/>, а если оно пустое — <see cref="Id"/>.</summary>
    public string Title => string.IsNullOrWhiteSpace(DisplayName) ? Id : DisplayName;

    /// <summary>
    /// Запись для Core. Неверные данные (в том числе отрицательная база) дают исключение конструкторов
    /// <see cref="StartingItem"/> и <see cref="HeroClassSpec"/>. База основных передаётся всегда: у класса из данных
    /// она своя, общая база из <see cref="LevelRulesDef"/> ему не нужна. Характеристики приёма на ПКМ
    /// (<see cref="HeroMoveDef.UsedStats"/>) уходят в <see cref="HeroClassSpec.MoveStats"/>.
    /// </summary>
    /// <param name="rarity">Редкость стартовых предметов (<see cref="ProfileRulesDef.StartingRarity"/>).</param>
    /// <param name="level">Уровень стартовых предметов (<see cref="ProfileRulesDef.StartingItemLevel"/>).</param>
    public HeroClassSpec ToSpec(Rarity rarity, int level)
    {
        var items = new List<StartingItem>();
        if (!string.IsNullOrWhiteSpace(StartingWeapon1))
            items.Add(new StartingItem(EquipSlot.Weapon1, StartingWeapon1, rarity, level));
        if (!string.IsNullOrWhiteSpace(StartingWeapon2))
            items.Add(new StartingItem(EquipSlot.Weapon2, StartingWeapon2, rarity, level));
        if (!string.IsNullOrWhiteSpace(StartingShield))
            items.Add(new StartingItem(EquipSlot.Shield, StartingShield, rarity, level));
        var basePrimaries = new Dictionary<StatId, float>
        {
            [StatId.Strength] = BaseStrength,
            [StatId.Agility] = BaseAgility,
            [StatId.Intelligence] = BaseIntelligence,
            [StatId.Endurance] = BaseEndurance,
        };
        return new HeroClassSpec(Id, HasShieldSlot, items, basePrimaries, SecondaryMove?.UsedStats,
            Talents?.ToSpec(Id));
    }
}
