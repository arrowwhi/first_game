using System.Text.Json.Nodes;

namespace Game.Core.Save;

/// <summary>
/// Перевод классов героя из старых сохранений. До версии 3 файл хранил класс номером (перечисление, которого больше
/// нет), с версии 3 — строковым Id ресурса. Таблица номеров постоянна: это формат уже записанных файлов, а не список
/// классов игры. Новый класс сюда не добавляется, он сразу пишется строкой.
/// </summary>
internal static class LegacyHeroClasses
{
    // Имена полей JSON, как их пишет SaveJsonContext (camelCase).
    private const string HeroField = "hero";
    private const string ClassField = "class";
    private const string KitsField = "startingKitsGiven";

    /// <summary>
    /// Id класса по номеру из файла версии 2. Незнакомый номер возвращается текстом (<c>"42"</c>): такого класса нет
    /// в правилах, и загрузка ответит обычным предупреждением о неизвестном классе.
    /// </summary>
    public static string IdOf(int number) => number switch
    {
        1 => "warrior",
        2 => "archer",
        3 => "mage",
        _ => number.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// Заменяет номера классов строковыми Id прямо в дереве JSON, до разбора в <see cref="SaveData"/>: дальше код знает
    /// только строки. Нет полей (версия 1) — ничего не меняется.
    /// </summary>
    /// <returns><c>null</c> — переведено; иначе что не так: класс записан не целым числом.</returns>
    public static string? Upgrade(JsonObject root)
    {
        if (root[HeroField] is not JsonObject hero)
            return null;

        if (hero[ClassField] is { } heroClass)
        {
            if (!TryNumber(heroClass, out int number))
                return $"{HeroField}.{ClassField} должно быть целым числом.";
            hero[ClassField] = IdOf(number);
        }

        if (hero[KitsField] is not JsonArray kits)
            return null;
        for (int i = 0; i < kits.Count; i++)
        {
            if (!TryNumber(kits[i], out int number))
                return $"{HeroField}.{KitsField}[{i}] должно быть целым числом.";
            kits[i] = IdOf(number);
        }

        return null;
    }

    private static bool TryNumber(JsonNode? node, out int number)
    {
        number = 0;
        return node is JsonValue value && value.TryGetValue(out number);
    }
}
