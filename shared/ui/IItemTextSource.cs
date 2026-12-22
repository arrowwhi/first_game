namespace Game.Shared;

/// <summary>
/// Поставщик отображаемых названий предметов для виджетов (<see cref="ItemTooltip"/>): название базы по Id базы,
/// название бонуса по Id бонуса. Виджеты общего слоя не знают ресурсов предметов (shared не ссылается на features),
/// поэтому названия приходят через этот интерфейс, а реализует его слой предметов (<c>Game.Items.ItemDatabaseTexts</c>).
/// Экран передаёт поставщика в виджет через <c>Setup(...)</c>.
/// </summary>
// interface в C# — как абстрактный класс C++ из одних чисто виртуальных функций, без полей и деструктора.
public interface IItemTextSource
{
    /// <summary>Название базы; <c>null</c> или пустая строка — названия нет, виджет покажет Id.</summary>
    string? BaseName(string baseId);

    /// <summary>Название бонуса; <c>null</c> или пустая строка — названия нет, виджет покажет Id.</summary>
    string? AffixName(string affixId);
}
