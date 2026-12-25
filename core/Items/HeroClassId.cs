namespace Game.Core.Items;

/// <summary>
/// Класс героя (DESIGN.md, 6.6) в коде — строка: Id ресурса класса, равный имени файла в <c>data/classes/</c>.
/// Списка классов в коде нет: он в данных (<c>ProfileRules.Classes</c>), поэтому новый класс добавляется без правки
/// кода. Здесь только «без класса» — пустая строка.
/// <para>
/// Строки сравниваются оператором <c>==</c>: в C# он сравнивает содержимое, как у <c>std::string</c>, а не указатели.
/// </para>
/// </summary>
public static class HeroClassId
{
    /// <summary>
    /// Без класса. У базы — броня и амулет, их надевает любой класс. У экипировки — класс не задан
    /// и проверки класса нет (<see cref="Equipment.Class"/>).
    /// </summary>
    // const — константа времени компиляции: годится и для значения параметра по умолчанию.
    public const string None = "";

    /// <summary>Класса нет: пустая строка (или одни пробелы, или <c>null</c> — в данных это ошибка, а не класс).</summary>
    public static bool IsNone(string? id) => string.IsNullOrWhiteSpace(id);
}
