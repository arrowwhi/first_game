using System.Text.RegularExpressions;

namespace Game.Core.Save;

/// <summary>
/// Правила строкового <c>Id</c> ресурса данных (CLAUDE.md, «Данные», правило 4): Id равен имени файла без расширения
/// и после появления сохранений не меняется, потому что сохранение ссылается на Id, а не на путь. Здесь проверяется
/// только новый Id — например, у копии ресурса, которую создаёт админка данных: snake_case, длина, уникальность среди
/// уже занятых. Работа с файлами — в слое Godot.
/// </summary>
public static partial class DataId
{
    /// <summary>Самый длинный допустимый Id: имя файла должно оставаться читаемым.</summary>
    public const int MaxLength = 48;

    // snake_case: строчные латинские буквы и цифры, слова через одно подчёркивание, первая — буква.
    // [GeneratedRegex] собирает автомат при компиляции, как constexpr-таблица в C++, а не разбор строки при запуске.
    [GeneratedRegex("^[a-z][a-z0-9]*(_[a-z0-9]+)*$")]
    private static partial Regex SnakeCase();

    /// <summary>Записан ли Id в snake_case допустимой длины.</summary>
    public static bool IsWellFormed(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= MaxLength && SnakeCase().IsMatch(id);

    /// <summary>
    /// Что не так с новым Id; <c>null</c> — Id подходит. Сравнение с занятыми — точное, с учётом регистра
    /// (занятые Id тоже в snake_case).
    /// </summary>
    /// <param name="id">Новый Id.</param>
    /// <param name="taken">Id, которые уже есть в данных (все ресурсы, не только своего вида).</param>
    public static string? Problem(string? id, IReadOnlySet<string> taken)
    {
        if (string.IsNullOrWhiteSpace(id))
            return "Id пуст.";
        if (id.Length > MaxLength)
            return $"Id длиннее {MaxLength} знаков.";
        if (!SnakeCase().IsMatch(id))
            return "Id пишется в snake_case: строчные латинские буквы и цифры, слова через «_», первая — буква.";
        if (taken.Contains(id))
            return $"Id «{id}» уже занят.";
        return null;
    }
}
