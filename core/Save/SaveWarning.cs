namespace Game.Core.Save;

/// <summary>
/// Что при загрузке пришлось пропустить или поправить. Загрузка при этом продолжается.
/// Числа явные, как у остальных перечислений: значения не переставлять и не переиспользовать.
/// </summary>
public enum SaveWarningKind
{
    /// <summary>Базы предмета с таким Id нет в данных: предмет пропущен.</summary>
    ItemBaseMissing = 1,

    /// <summary>Бонуса с таким Id нет в данных: пропущен только бонус.</summary>
    AffixMissing = 2,

    /// <summary>Бонус без Id, без значения, с не конечным значением или повторный: пропущен только бонус.</summary>
    AffixInvalid = 3,

    /// <summary>У предмета нет Id базы, уровня или редкости, либо уровень меньше 1: предмет пропущен.</summary>
    ItemInvalid = 4,

    /// <summary>Число редкости вне <c>Rarity</c>: предмет пропущен.</summary>
    RarityUnknown = 5,

    /// <summary>Место экипировки не указано или число вне <c>EquipSlot</c>: предмет отправлен в рюкзак.</summary>
    EquipSlotUnknown = 6,

    /// <summary>Место не принимает предмет или уже занято: предмет отправлен в рюкзак.</summary>
    EquipSlotRejected = 7,

    /// <summary>Предмет не поместился в рюкзак: пропущен.</summary>
    BackpackFull = 8,

    /// <summary>Запись разложенных очков без характеристики, без очков, с неосновной или повторной характеристикой: пропущена.</summary>
    StatUnknown = 9,

    /// <summary>Запись ступени с пустым Id уровня или ступенью меньше 1: пропущена.</summary>
    TierInvalid = 10,

    /// <summary>Ступень выше последней в правилах: снижена до последней.</summary>
    TierClamped = 11,

    /// <summary>Активное оружие указывает не на место для оружия: взято <c>Weapon1</c>.</summary>
    ActiveWeaponInvalid = 12,

    /// <summary>
    /// Товар магазина не поместился: товаров больше <c>ShopRules.StockSize</c> (размер уменьшили) или у правил
    /// нет магазина. Товар пропущен.
    /// </summary>
    ShopStockDropped = 13,
}

/// <summary>Одно предупреждение загрузки: вид и текст для журнала (что и где лежало).</summary>
// Позиционная запись: свойства, конструктор и сравнение по значению компилятор пишет сам.
public sealed record SaveWarning(SaveWarningKind Kind, string Message);
