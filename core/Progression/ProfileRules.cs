using System.Diagnostics.CodeAnalysis;
using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Progression;

/// <summary>
/// Правила, из которых собирается профиль героя (<see cref="HeroProfile"/>): характеристики, уровни,
/// ступени сложности, вместимость рюкзака и магазин. Одни и те же правила нужны и новому профилю, и загрузке сохранения.
/// <para>
/// Магазин необязателен: правила магазина и цены передаются вместе или не передаются вовсе. Без них у профиля
/// нет магазина (<see cref="HeroProfile.Shop"/> равен <c>null</c>) — так собирают профиль проверки, которым магазин
/// не нужен. Игра берёт правила из <c>profile_rules.tres</c>, где магазин есть.
/// </para>
/// </summary>
// Класс, а не record: правила внутри — классы со словарями, и сравнение record по значению сравнило бы их по ссылке.
public sealed class ProfileRules
{
    /// <param name="stats">Как производные характеристики считаются из основных.</param>
    /// <param name="levels">Стоимость уровней, очки за уровень, стартовые основные.</param>
    /// <param name="difficulty">Ступени сложности.</param>
    /// <param name="backpackCapacity">Вместимость рюкзака. Не меньше 1.</param>
    /// <param name="shop">Размер ассортимента и веса редкостей магазина; <c>null</c> — магазина нет.</param>
    /// <param name="prices">Цены магазина; <c>null</c> — магазина нет. Задаётся вместе с <paramref name="shop"/>.</param>
    /// <exception cref="ArgumentNullException">Одно из обязательных правил равно <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Вместимость меньше 1.</exception>
    /// <exception cref="ArgumentException">Задано только одно из <paramref name="shop"/> и <paramref name="prices"/>.</exception>
    // Магазин — необязательные параметры в конце: прежние вызовы (три правила и вместимость) компилируются как были.
    public ProfileRules(
        StatRules stats,
        LevelRules levels,
        DifficultyRules difficulty,
        int backpackCapacity = Backpack.DefaultCapacity,
        ShopRules? shop = null,
        PriceRules? prices = null)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(difficulty);
        ArgumentOutOfRangeException.ThrowIfLessThan(backpackCapacity, 1);
        if ((shop is null) != (prices is null))
            throw new ArgumentException("Правила магазина и цены задаются вместе: одно без другого магазин не соберёт.",
                shop is null ? nameof(shop) : nameof(prices));

        Stats = stats;
        Levels = levels;
        Difficulty = difficulty;
        BackpackCapacity = backpackCapacity;
        Shop = shop;
        Prices = prices;
    }

    public StatRules Stats { get; }

    public LevelRules Levels { get; }

    public DifficultyRules Difficulty { get; }

    public int BackpackCapacity { get; }

    /// <summary>Правила магазина; <c>null</c> — магазина нет.</summary>
    public ShopRules? Shop { get; }

    /// <summary>Цены магазина; <c>null</c> — магазина нет.</summary>
    public PriceRules? Prices { get; }

    /// <summary>Есть ли магазин: заданы и <see cref="Shop"/>, и <see cref="Prices"/>.</summary>
    // [MemberNotNullWhen] — подсказка компилятору: после проверки HasShop == true оба свойства не null.
    [MemberNotNullWhen(true, nameof(Shop), nameof(Prices))]
    public bool HasShop => Shop is not null && Prices is not null;
}
