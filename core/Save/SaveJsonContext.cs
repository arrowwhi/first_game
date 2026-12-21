using System.Text.Json.Serialization;

namespace Game.Core.Save;

/// <summary>
/// Настройки JSON сохранения в одном месте и код (де)сериализации, который пишет генератор исходников при сборке.
/// Без рефлексии во время игры: такой код не ломается при обрезке сборки (trimming) и AOT.
/// Имена полей в camelCase (<c>unspentPoints</c>); ключи словаря ступеней (Id уровней) не меняются.
/// </summary>
// partial — класс дописывается в нескольких местах: эту часть пишем мы, остальное генератор System.Text.Json.
// В C++ похожего нет; ближе всего код, который выдаёт препроцессор или внешняя кодогенерация вроде protoc.
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true)]
[JsonSerializable(typeof(SaveData))]
internal sealed partial class SaveJsonContext : JsonSerializerContext
{
}
