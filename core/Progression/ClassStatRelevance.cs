using Game.Core.Stats;

namespace Game.Core.Progression;

/// <summary>
/// Какие производные характеристики показывать игроку при данном классе героя (DESIGN.md, 6.6). Одно правило для
/// всех мест лагеря, где игрок видит производные: список «Производные» и столбец «что дают основные» экрана
/// характеристик, панель характеристик в снаряжении. Отладочная панель его не зовёт: там полный список.
/// <para>
/// Решает класс как данные, а не его номер: прочность щита (<see cref="StatId.ShieldDurability"/>) видна классу
/// со слотом щита (<see cref="HeroClassSpec.HasShieldSlot"/>), прочность барьера (<see cref="StatId.BarrierCapacity"/>)
/// и любая другая производная из <see cref="ClassBound"/> — классу, чей приём на ПКМ её читает
/// (<see cref="HeroClassSpec.MoveStats"/>). Новый класс со щитом или барьером получает строки сам.
/// Остальные производные работают у любого класса и видны всегда. Без класса (<c>null</c>: профиль без классов,
/// <see cref="HeroClassId.None"/>) видно всё, как до классов.
/// </para>
/// </summary>
public static class ClassStatRelevance
{
    /// <summary>
    /// Производные, которые работают только у щита или у приёма класса на ПКМ; остальные нужны любому классу.
    /// Новый приём со своей характеристикой добавляет её сюда, иначе она видна всем классам (безопасная сторона).
    /// </summary>
    public static IReadOnlyList<StatId> ClassBound { get; } = [StatId.ShieldDurability, StatId.BarrierCapacity];

    /// <summary>
    /// Показывать ли характеристику <paramref name="stat"/> герою класса <paramref name="heroClass"/>.
    /// Основные и производные вне <see cref="ClassBound"/> видны всегда.
    /// </summary>
    /// <param name="heroClass">Класс героя; <c>null</c> — классов нет, видно всё.</param>
    public static bool IsShown(StatId stat, HeroClassSpec? heroClass)
    {
        if (heroClass is null || !ClassBound.Contains(stat))
            return true;
        return heroClass.MoveStats.Contains(stat) || (stat == StatId.ShieldDurability && heroClass.HasShieldSlot);
    }

    /// <summary>
    /// Производные, которые растут от основной <paramref name="primary"/> (<see cref="StatRules.DerivedFrom"/>) и видны
    /// классу (<see cref="IsShown"/>), в том же порядке. Пусто — у основной нет связей или все они классу не нужны;
    /// различить можно по <see cref="StatRules.DerivedFrom"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Правила равны <c>null</c>.</exception>
    public static IReadOnlyList<StatId> ShownDerivedFrom(StatRules rules, StatId primary, HeroClassSpec? heroClass)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.DerivedFrom(primary).Where(id => IsShown(id, heroClass)).ToList();
    }
}
