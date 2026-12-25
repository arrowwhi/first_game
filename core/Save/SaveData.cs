using System.Text.Json.Serialization;

namespace Game.Core.Save;

/// <summary>
/// Сохранение профиля героя в виде простых данных для JSON (DESIGN.md, 10). Здесь только числа, строки,
/// списки и словари: объектов логики, ссылок на ресурсы и путей <c>res://</c> нет. Предметы и бонусы
/// ссылаются на данные по строковому Id (CLAUDE.md, «Данные», правила 4 и 7), перечисления хранятся числом.
/// <para>
/// Поля допускают <c>null</c> намеренно: так видно, какого поля не было в файле. Обязательные поля
/// перечислены в <see cref="FindMissingRequired"/>; отсутствующий список читается как пустой.
/// Собирает объект <see cref="SaveMapper.Capture"/>, превращает в JSON и обратно <see cref="SaveSerializer"/>.
/// </para>
/// </summary>
// Изменяемые классы с { get; set; }: так их проще всего заполняет System.Text.Json.
// В C++ это были бы простые struct с публичными полями (std::optional там, где поле может отсутствовать).
public sealed class SaveData
{
    /// <summary>
    /// Текущая версия формата. Растёт при несовместимом изменении схемы.
    /// <list type="bullet">
    /// <item>1 — до классов героя.</item>
    /// <item>2 — класс героя и классы с выданным стартовым набором (<see cref="HeroSave.Class"/>,
    /// <see cref="HeroSave.StartingKitsGiven"/>, DESIGN.md, 6.6). Версия 1 читается и переводится на ходу
    /// (<see cref="SaveMapper.Restore"/>): герой становится классом по умолчанию, чужое оружие уходит в рюкзак.
    /// Поэтому старая сборка версию 2 не читает: она открыла бы героя-лучника с луком как воина без класса.</item>
    /// <item>3 — классы пишутся строковым Id ресурса (<c>"mage"</c>), а не номером: класс добавляется данными, номеров
    /// больше нет. Номера версии 2 переводит в Id <see cref="LegacyHeroClasses"/> при чтении JSON.</item>
    /// </list>
    /// </summary>
    public const int CurrentVersion = 3;

    /// <summary>С этой версии классы героя записаны строковым Id; раньше — номером.</summary>
    internal const int StringClassVersion = 3;

    /// <summary>Версия формата. Обязательное поле.</summary>
    public int? Version { get; set; }

    /// <summary>Уровень и очки героя. Обязательное поле.</summary>
    public HeroSave? Hero { get; set; }

    /// <summary>Золото. Обязательное поле.</summary>
    public int? Gold { get; set; }

    /// <summary>Открытые ступени: Id уровня → высшая открытая ступень. Уровней без записи здесь нет.</summary>
    public Dictionary<string, int>? Tiers { get; set; }

    /// <summary>Надетые предметы и активное оружие.</summary>
    public EquipmentSave? Equipment { get; set; }

    /// <summary>Рюкзак: предметы в порядке ячеек.</summary>
    public List<ItemSave>? Backpack { get; set; }

    /// <summary>
    /// Ассортимент магазина по порядку. Поле добавочное, версию формата не меняет: файл без него (сохранённый до
    /// появления магазина) читается как пустой ассортимент, а старая сборка лишнее поле пропускает.
    /// Заполнить пустой ассортимент — дело вызывающего (лагерь при входе).
    /// </summary>
    public List<ItemSave>? ShopStock { get; set; }

    /// <summary>
    /// Рекорд бесконечного режима (<c>HeroProfile.EndlessBest</c>, PLAN.md, шаг 14): наибольшее число пройденных комнат.
    /// Поле добавочное, версию формата не меняет, как <see cref="ShopStock"/>: файл без него читается с рекордом 0,
    /// а старая сборка лишнее поле пропускает.
    /// </summary>
    public int? EndlessBest { get; set; }

    /// <summary>
    /// Путь первого отсутствующего обязательного поля в именах JSON (<c>"hero.level"</c>); <c>null</c> — все на месте.
    /// Обязательны: <c>version</c>, <c>hero</c> с <c>level</c>, <c>experience</c>, <c>unspentPoints</c>, <c>gold</c>.
    /// Значения не проверяются: это работа <see cref="SaveMapper.Restore"/>.
    /// </summary>
    public string? FindMissingRequired()
    {
        if (Version is null)
            return "version";
        if (Hero is null)
            return "hero";
        if (Hero.Level is null)
            return "hero.level";
        if (Hero.Experience is null)
            return "hero.experience";
        if (Hero.UnspentPoints is null)
            return "hero.unspentPoints";
        if (Gold is null)
            return "gold";
        return null;
    }
}

/// <summary>Уровень героя: <c>HeroLevel</c> в простых числах.</summary>
public sealed class HeroSave
{
    public int? Level { get; set; }

    /// <summary>Опыт внутри текущего уровня, как <c>HeroLevel.Experience</c>.</summary>
    public int? Experience { get; set; }

    public int? UnspentPoints { get; set; }

    /// <summary>Разложенные очки по основным характеристикам.</summary>
    public List<AllocatedSave>? Allocated { get; set; }

    /// <summary>
    /// Id класса героя (<c>HeroClassDef.Id</c>), с версии 2. Нет поля (версия 1) — класс выводится из надетого.
    /// У профиля без класса (правила без классов) поле не пишется.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Class { get; set; }

    /// <summary>
    /// Id классов, которым стартовый набор уже выдан, с версии 2. Нет поля при чтении версии 1 —
    /// выдан классу по умолчанию: герой до классов начинал с его набором.
    /// </summary>
    public List<string?>? StartingKitsGiven { get; set; }

    /// <summary>
    /// Раскладки талантов (DESIGN.md, 6.7): Id класса → ранги и выбранная ветка. Пустых раскладок здесь нет.
    /// Поле добавочное, версию формата не меняет: файл без него читается с пустыми раскладками, а старая сборка
    /// лишнее поле пропускает (и теряет раскладку при записи — очки при этом остаются свободными).
    /// </summary>
    public Dictionary<string, TalentsSave?>? Talents { get; set; }
}

/// <summary>Раскладка талантов одного класса (<c>TalentLoadout</c>).</summary>
public sealed class TalentsSave
{
    /// <summary>Id выбранной ветки группы (стихия мага); нет поля — не выбрана или выбирать не из чего.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Branch { get; set; }

    /// <summary>Id узла → ранг, только взятые узлы. Свободные очки не хранятся: они считаются от уровня.</summary>
    public Dictionary<string, int?>? Ranks { get; set; }
}

/// <summary>Сколько очков разложено в одну основную характеристику.</summary>
public sealed class AllocatedSave
{
    /// <summary>Характеристика числом <c>StatId</c>, как в .tres.</summary>
    public int? Stat { get; set; }

    public int? Points { get; set; }
}

/// <summary>Экипировка: занятые места и активное место для оружия.</summary>
public sealed class EquipmentSave
{
    /// <summary>Занятые места. Пустых мест здесь нет.</summary>
    public List<EquippedSave>? Slots { get; set; }

    /// <summary>Активное место для оружия числом <c>EquipSlot</c>; нет поля — <c>Weapon1</c>.</summary>
    public int? ActiveWeapon { get; set; }
}

/// <summary>Предмет в одном месте экипировки.</summary>
public sealed class EquippedSave
{
    /// <summary>Место числом <c>EquipSlot</c>.</summary>
    public int? Slot { get; set; }

    public ItemSave? Item { get; set; }
}

/// <summary>
/// Предмет: Id базы, уровень, редкость и выпавшие бонусы. Числа базы (урон, броня) не хранятся:
/// они берутся из базы по Id и уровню, как при генерации. У именного предмета ещё <see cref="NamedId"/>.
/// </summary>
public sealed class ItemSave
{
    /// <summary>Id базы (<c>ItemBaseSpec.Id</c>).</summary>
    public string? BaseId { get; set; }

    public int? Level { get; set; }

    /// <summary>Редкость числом <c>Rarity</c>.</summary>
    public int? Rarity { get; set; }

    /// <summary>Бонусы в порядке выпадения.</summary>
    public List<AffixSave>? Affixes { get; set; }

    /// <summary>
    /// Id именного предмета (<c>NamedItemSpec.Id</c>); нет поля — обычный предмет. Поле добавочное, версию формата
    /// не меняет, как <see cref="SaveData.ShopStock"/>: старый файл читается как раньше, старая сборка поле пропускает.
    /// Бонусы именного хранятся в <see cref="Affixes"/>, как у обычного: сохранение хранит то, что выпало.
    /// </summary>
    // Атрибут — подсказка генератору JSON: null не пишется, и у обычного предмета поля в файле нет вовсе.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NamedId { get; set; }
}

/// <summary>
/// Выпавший бонус: Id и итоговое значение. Характеристика и вид бонуса не хранятся,
/// при загрузке они берутся из <c>AffixSpec</c> по Id.
/// </summary>
public sealed class AffixSave
{
    /// <summary>Id бонуса (<c>AffixSpec.Id</c>).</summary>
    public string? AffixId { get; set; }

    /// <summary>Итоговое значение с учётом уровня предмета, как <c>AffixRoll.Value</c>.</summary>
    public float? Value { get; set; }
}
