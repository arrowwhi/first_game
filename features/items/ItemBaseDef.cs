using Game.Core.Items;
using Game.Player;
using Game.Weapons;
using Godot;

namespace Game.Items;

/// <summary>
/// База предмета: тип и главное свойство на уровне предмета 1 (DESIGN.md, 6.3). Экземпляры лежат в data/items/bases/.
/// У оружия главное свойство берётся из <see cref="Weapon"/>: тип, урон, скорость атаки и дальность — те же числа,
/// по которым работает узел оружия. У щита — угол блока из <see cref="Shield"/> и своя прибавка к прочности
/// <see cref="ShieldDurability"/>. У шлема, нагрудника и сапог — <see cref="Armor"/>. У амулета главного свойства нет.
/// В Core уходит через <see cref="ToSpec"/> как <see cref="ItemBaseSpec"/>. Во время игры только читается.
/// </summary>
/// <remarks>
/// ЧЕРНОВИК для щита: в <see cref="ShieldDef"/> нет прочности, её даёт характеристика ShieldDurability (от Силы).
/// Поэтому прочность щита-предмета — своё поле базы: прибавка к этой характеристике, которая растёт с уровнем.
/// Ссылка items → player разрешена порядком фич (CLAUDE.md, правило 3 зависимостей) и нужна только ради ShieldDef.
/// </remarks>
[GlobalClass]
public partial class ItemBaseDef : Resource
{
    /// <summary>Имя файла .tres без расширения. Его пишет сохранение: после появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>
    /// Название для интерфейса («Меч»). В отличие от <see cref="Id"/>, его можно менять когда угодно:
    /// сохранение ссылается на Id, а не на название. Пустое — интерфейс покажет Id.
    /// </summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>
    /// Значок для интерфейса: ячейка предмета, подсказка, сообщение о добыче. Белый рисунок на прозрачном фоне
    /// (assets/own/ui/item_icons/), интерфейс подкрашивает его сам. Как и <see cref="DisplayName"/>, в сохранение
    /// и в Core не попадает. Обязателен у каждой базы (проверяет <see cref="ItemDataCheck"/>); пустой — интерфейс
    /// покажет букву по типу предмета.
    /// </summary>
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>Тип предмета: куда надевается. В .tres хранится числом (<see cref="ItemSlot"/>).</summary>
    [Export] public ItemSlot Slot { get; set; } = ItemSlot.Weapon;

    /// <summary>
    /// Класс героя, который может это надеть (DESIGN.md, 6.6): обязателен у оружия и щита, у брони и амулета
    /// <see cref="Core.Items.HeroClass.None"/> (0). В .tres хранится числом (<see cref="Core.Items.HeroClass"/>).
    /// </summary>
    [Export] public HeroClass HeroClass { get; set; } = HeroClass.None;

    /// <summary>
    /// Рост за уровень: число на уровне L равно <c>число × (1 + рост × (L − 1))</c>. Растут урон, броня
    /// и значения бонусов предмета; скорость атаки и дальность не растут.
    /// </summary>
    [Export] public float LevelGrowth { get; set; } = 0.1f;

    /// <summary>Оружие этой базы: только у <see cref="ItemSlot.Weapon"/>, у остальных пусто.</summary>
    [Export] public WeaponDef? Weapon { get; set; }

    /// <summary>Броня на уровне 1: только у шлема, нагрудника и сапог, у остальных 0.</summary>
    [Export] public float Armor { get; set; }

    /// <summary>Щит этой базы: только у <see cref="ItemSlot.Shield"/>, у остальных пусто. Отсюда угол блока.</summary>
    [Export] public ShieldDef? Shield { get; set; }

    /// <summary>
    /// Прибавка щита к характеристике ShieldDurability на уровне 1: только у щита, у остальных 0. Растёт с уровнем.
    /// </summary>
    [Export] public float ShieldDurability { get; set; }

    /// <summary>
    /// Запись для Core. Неверная комбинация полей (оружие без <see cref="Weapon"/>, <see cref="Weapon"/> у брони,
    /// щит без <see cref="Shield"/> или прочности, броня у амулета, отрицательный рост, оружие без класса или класс у брони) даёт исключение конструктора <see cref="ItemBaseSpec"/>: своей проверки здесь нет.
    /// </summary>
    // ?. и ?? — как «weapon ? weapon->Damage : 0» в C++: при пустом Weapon в запись уходят null и нули,
    // и конструктор сам решает, допустимо ли это для слота.
    public ItemBaseSpec ToSpec() => new(
        Id,
        Slot,
        LevelGrowth,
        weaponType: Weapon?.Type,
        damage: Weapon?.Damage ?? 0f,
        attackSpeed: Weapon?.AttackSpeed ?? 0f,
        range: Weapon?.Range ?? 0f,
        armor: Armor,
        shieldDurability: ShieldDurability,
        blockAngle: Shield?.BlockAngle ?? 0f,
        heroClass: HeroClass);
}
