namespace Game.Core.Items;

/// <summary>
/// Редкость предмета: задаёт, сколько случайных бонусов выпадает при генерации.
/// Числа явные: в .tres и сохранениях хранится число, поэтому значения не переставлять и не переиспользовать.
/// </summary>
public enum Rarity
{
    Common = 1,
    Uncommon = 2,
    Rare = 3,
    Epic = 4,
}

/// <summary>Вопросы к <see cref="Rarity"/>.</summary>
public static class RarityExtensions
{
    /// <summary>
    /// Сколько бонусов выпадает у предмета этой редкости: 0, 1, 2, 3 (таблица DESIGN.md, 6.3).
    /// Это правило генератора; именной предмет собирается вручную и может иметь другое число.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Число вне перечисления.</exception>
    public static int AffixCount(this Rarity rarity) => rarity switch
    {
        Rarity.Common => 0,
        Rarity.Uncommon => 1,
        Rarity.Rare => 2,
        Rarity.Epic => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Неизвестная редкость."),
    };
}
