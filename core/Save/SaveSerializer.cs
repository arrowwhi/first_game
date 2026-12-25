using System;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Game.Core.Save;

/// <summary>
/// <see cref="SaveData"/> в строку JSON и обратно. Файлов здесь нет: читать и писать <c>user://save.json</c>
/// будет слой Godot. Настройки JSON заданы один раз в <see cref="SaveJsonContext"/>.
/// <para>
/// Чтение проверяет только формат: синтаксис JSON, версию и обязательные поля. Значения (уровень не меньше 1,
/// известные Id и числа перечислений) проверяет <see cref="SaveMapper.Restore"/>.
/// </para>
/// </summary>
public static class SaveSerializer
{
    private const string VersionField = "version";

    /// <summary>Сохранение в JSON с отступами. Числа <c>float</c> записываются так, что читаются обратно точно.</summary>
    /// <exception cref="ArgumentNullException">Данные равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Среди чисел <c>float</c> есть NaN или бесконечность: в JSON их нет.</exception>
    public static string ToJson(SaveData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return JsonSerializer.Serialize(data, SaveJsonContext.Default.SaveData);
    }

    /// <summary>
    /// Читает сохранение из строки. Порядок проверок: синтаксис JSON и корень-объект (<see cref="SaveError.Corrupted"/>),
    /// поле <c>version</c> (<see cref="SaveError.MissingField"/>; не целое число или меньше 1 — <see cref="SaveError.Corrupted"/>;
    /// больше <see cref="SaveData.CurrentVersion"/> — <see cref="SaveError.UnsupportedVersion"/>), типы полей
    /// (<see cref="SaveError.Corrupted"/>), остальные обязательные поля (<see cref="SaveError.MissingField"/>).
    /// В файлах до версии 3 номера классов героя переводятся в строковые Id (<see cref="LegacyHeroClasses"/>).
    /// Версия читается до разбора остального: у более новой версии схема может отличаться.
    /// </summary>
    /// <exception cref="ArgumentNullException">Строка равна <c>null</c>.</exception>
    public static SaveResult<SaveData> TryFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        // using — объект освобождается в конце блока, как деструктор в C++ (JsonDocument берёт память из пула).
        using JsonDocument? document = ParseOrNull(json, out string? parseError);
        if (document is null)
            return SaveResult<SaveData>.Failure(SaveError.Corrupted, $"Повреждённый JSON: {parseError}");

        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            return SaveResult<SaveData>.Failure(SaveError.Corrupted, $"Корень сохранения должен быть объектом, а это {root.ValueKind}.");

        if (!root.TryGetProperty(VersionField, out JsonElement versionElement) || versionElement.ValueKind == JsonValueKind.Null)
            return SaveResult<SaveData>.Failure(SaveError.MissingField, "Нет обязательного поля version.");
        if (versionElement.ValueKind != JsonValueKind.Number || !versionElement.TryGetInt32(out int version))
            return SaveResult<SaveData>.Failure(SaveError.Corrupted, "Поле version должно быть целым числом.");
        if (version < 1)
            return SaveResult<SaveData>.Failure(SaveError.Corrupted, $"Версия {version} меньше 1.");
        if (version > SaveData.CurrentVersion)
            return SaveResult<SaveData>.Failure(
                SaveError.UnsupportedVersion,
                $"Версия сохранения {version} новее поддерживаемой {SaveData.CurrentVersion}.");

        SaveData? data;
        try
        {
            if (version < SaveData.StringClassVersion)
            {
                // Старый файл: номера классов заменяются Id в дереве JSON, и дальше схема одна.
                JsonObject upgraded = JsonObject.Create(root)!;
                if (LegacyHeroClasses.Upgrade(upgraded) is { } classError)
                    return SaveResult<SaveData>.Failure(SaveError.Corrupted, $"Неверный тип поля: {classError}");
                data = upgraded.Deserialize(SaveJsonContext.Default.SaveData);
            }
            else
            {
                data = root.Deserialize(SaveJsonContext.Default.SaveData);
            }
        }
        catch (JsonException e)
        {
            return SaveResult<SaveData>.Failure(SaveError.Corrupted, $"Неверный тип поля: {e.Message}");
        }
        catch (ArgumentException e)
        {
            // JsonObject (путь старых версий) на повторе ключа бросает ArgumentException, а не JsonException.
            return SaveResult<SaveData>.Failure(SaveError.Corrupted, $"Повторяющееся поле: {e.Message}");
        }

        // Корень уже проверен как объект, поэтому null здесь не бывает; проверка для компилятора.
        if (data is null)
            return SaveResult<SaveData>.Failure(SaveError.Corrupted, "Пустое сохранение.");
        if (data.FindMissingRequired() is { } missing)
            return SaveResult<SaveData>.Failure(SaveError.MissingField, $"Нет обязательного поля {missing}.");

        return SaveResult<SaveData>.Success(data);
    }

    // Синтаксическая ошибка JSON превращается в null и текст: дальше метод работает с результатом, а не с исключением.
    private static JsonDocument? ParseOrNull(string json, out string? error)
    {
        try
        {
            error = null;
            return JsonDocument.Parse(json);
        }
        catch (JsonException e)
        {
            error = e.Message;
            return null;
        }
    }
}
