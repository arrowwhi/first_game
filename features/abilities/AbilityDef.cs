using Game.Core.Abilities;
using Game.Core.Combat;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Описание способности: что показать на карточке выбора и что нужно правилам выбора (вид, привязка к оружию,
/// предел взятий, вес). Экземпляры лежат в data/abilities/, набор собирает <see cref="AbilityPoolDef"/>.
/// В Core уходит через <see cref="ToSpec"/> как <see cref="AbilitySpec"/>. Во время игры только читается.
/// Числа эффекта лежат в наследнике (<see cref="StatModifierAbilityDef"/>, <see cref="FireballDef"/>,
/// <see cref="SplitArrowDef"/>, <see cref="HealOnKillDef"/>), а поведение — в объекте эффекта, который наследник
/// создаёт на заход (<see cref="CreateEffect"/>). Сам ресурс состояния захода не хранит.
/// </summary>
// Наследники ресурса работают как наследники класса в C++: поле типа AbilityDef принимает и FireballDef,
// а в .tres записан скрипт конкретного наследника.
[GlobalClass]
public partial class AbilityDef : Resource
{
    /// <summary>Значение <see cref="Weapon"/> для общей способности: подходит к любому оружию.</summary>
    public const int AnyWeapon = 0;

    /// <summary>Имя файла .tres без расширения. После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Название на карточке выбора и в слоте HUD.</summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>Описание на карточке выбора.</summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";

    /// <summary>Пассивная (1), применяемая (2) или усиление (3). В .tres хранится числом.</summary>
    [Export] public AbilityKind Kind { get; set; } = AbilityKind.Passive;

    /// <summary>
    /// Привязка к оружию числом <see cref="WeaponType"/>: 1 — ближний бой, 2 — дальнобойное, 3 — магическое;
    /// 0 (<see cref="AnyWeapon"/>) — общая. Не <c>WeaponType?</c>: Godot не экспортирует перечисление,
    /// которого может не быть, поэтому «нет привязки» — отдельное число 0, которого в WeaponType нет.
    /// </summary>
    [Export(PropertyHint.Enum, "Общая:0,Ближний бой:1,Дальнобойное:2,Магическое:3")]
    public int Weapon { get; set; } = AnyWeapon;

    /// <summary>Сколько раз можно взять за заход. У применяемой ровно 1.</summary>
    [Export] public int MaxTakes { get; set; } = 1;

    /// <summary>Вес в предложении: больше — чаще. Сравнивается только с весами других кандидатов.</summary>
    [Export] public float Weight { get; set; } = 1f;

    /// <summary>Только у усиления: Id применяемой способности, которую оно улучшает. У остальных пусто.</summary>
    [Export] public string Upgrades { get; set; } = "";

    /// <summary>Значок для карточки и слота HUD. Можно не задавать: тогда виден только текст.</summary>
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>Тип оружия привязки; null — общая.</summary>
    // WeaponType? — значение, которого может не быть, как std::optional<WeaponType> в C++.
    public WeaponType? WeaponTypeOrNull => Weapon == AnyWeapon ? null : (WeaponType)Weapon;

    /// <summary>Запись для Core. Неверные значения дают исключение конструктора <see cref="AbilitySpec"/>.</summary>
    public AbilitySpec ToSpec() =>
        new(Id, Kind, WeaponTypeOrNull, MaxTakes, Weight, string.IsNullOrWhiteSpace(Upgrades) ? null : Upgrades);

    /// <summary>
    /// Ошибка данных наследника, которую не ловит <see cref="AbilitySpec"/> (например, неизвестное число перечисления);
    /// null — данные в порядке. Проверяет <see cref="RunAbilitiesController"/> при загрузке набора и пишет ошибку в журнал.
    /// </summary>
    public virtual string? DataError => null;

    /// <summary>
    /// Новый эффект способности на один заход (<see cref="AbilityEffect"/>). Зовёт <see cref="RunAbilitiesController"/>
    /// при первом взятии. null — у способности нет эффекта: она берётся без действия (контроллер пишет предупреждение).
    /// Применяемая обязана вернуть <see cref="ActiveAbilityEffect"/>.
    /// </summary>
    // virtual — как virtual в C++: наследник (FireballDef и другие) подменяет реализацию, а вызов через AbilityDef
    // попадает в неё. Ресурс не абстрактный: Godot должен уметь создать AbilityDef сам (в редакторе, при загрузке).
    public virtual AbilityEffect? CreateEffect() => null;
}
