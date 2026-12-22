using System.Globalization;

namespace Game.Core.Save;

/// <summary>
/// Имена служебных файлов рядом с сохранением: временный файл для записи и копия файла, который не загрузился.
/// Здесь только строки; работа с диском — в автозагрузке <c>Session</c> слоя Godot.
/// <para>
/// ЧЕРНОВИК формата: <c>save.json</c> → временный <c>save.json.tmp</c>, повреждённый
/// <c>save.corrupt-20261222-143005.json</c>. Время локальное, до секунды, без двоеточий: двоеточие запрещено
/// в именах файлов Windows, а сборка под Windows запланирована (DESIGN.md, 10).
/// </para>
/// </summary>
public static class SaveFileNames
{
    /// <summary>Суффикс временного файла.</summary>
    public const string TempSuffix = ".tmp";

    /// <summary>Метка перед временем в имени повреждённой копии.</summary>
    public const string CorruptMarker = ".corrupt-";

    private const string TimestampFormat = "yyyyMMdd-HHmmss";

    /// <summary>Имя временного файла для записи: <c>save.json</c> → <c>save.json.tmp</c>.</summary>
    /// <exception cref="ArgumentException">Пустое имя.</exception>
    public static string TempName(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        return fileName + TempSuffix;
    }

    /// <summary>
    /// Имя копии сохранения, которое не загрузилось: <c>save.json</c> и 22.12.2026 14:30:05 →
    /// <c>save.corrupt-20261222-143005.json</c>. Если такой файл уже есть, вызывающий повторяет с
    /// <paramref name="attempt"/> 1, 2, … и получает <c>save.corrupt-20261222-143005-1.json</c> и так далее.
    /// Расширение остаётся последним, чтобы копия открывалась как JSON.
    /// </summary>
    /// <param name="fileName">Имя файла сохранения без папки.</param>
    /// <param name="time">Когда обнаружена ошибка.</param>
    /// <param name="attempt">Номер попытки: 0 — без номера в имени. Не меньше 0.</param>
    /// <exception cref="ArgumentException">Пустое имя или имя с папкой.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Номер попытки меньше 0.</exception>
    public static string CorruptCopyName(string fileName, DateTime time, int attempt = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (fileName.IndexOfAny(['/', '\\']) >= 0)
            throw new ArgumentException("Нужно имя файла без папки.", nameof(fileName));
        ArgumentOutOfRangeException.ThrowIfNegative(attempt);

        // Path.GetExtension(".json") для "save.json" и "" для "save"; имя без точек тоже допустимо.
        string extension = Path.GetExtension(fileName);
        string stem = fileName[..^extension.Length];
        // InvariantCulture — цифры и порядок полей не зависят от языка системы.
        string stamp = time.ToString(TimestampFormat, CultureInfo.InvariantCulture);
        string suffix = attempt == 0 ? "" : $"-{attempt}";
        return $"{stem}{CorruptMarker}{stamp}{suffix}{extension}";
    }
}
