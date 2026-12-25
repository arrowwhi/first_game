---
tags: [модель]
---

# SaveSerializer

[[SaveData]] в строку JSON и обратно. Статический класс `Game.Core.Save.SaveSerializer`, файл `core/Save/SaveSerializer.cs`. Файлов здесь нет: читать и писать `user://save.json` будет слой Godot (план, шаг 10).

```csharp
public static class SaveSerializer
{
    public static string ToJson(SaveData data);
    public static SaveResult<SaveData> TryFromJson(string json);
}
```

- `ToJson` пишет JSON с отступами. Имена полей в camelCase, ключи словаря ступеней (Id уровней) не меняются. NaN и бесконечность в JSON записать нельзя: `ArgumentException`. Из [[SaveMapper]]`.Capture` они не приходят, бонус хранит только конечные числа.
- `TryFromJson` проверяет только **формат**. Значения (уровень ≥ 1, известные Id) проверяет [[SaveMapper]]`.Restore`. Результат — [[SaveResult]]; ошибки не исключениями, а значением [[SaveError]] с текстом.

## Порядок проверок

1. Синтаксис JSON, корень — объект. Иначе `Corrupted`.
2. Поле `version`: нет или `null` — `MissingField`; не целое число или меньше 1 — `Corrupted`; больше `SaveData.CurrentVersion` — `UnsupportedVersion`. Версия читается **до** разбора остального: у более новой версии схема может отличаться, и поле другого типа не должно превращать её в `Corrupted`.
3. Файл версии меньше 3: номера классов героя (`hero.class`, `hero.startingKitsGiven`) заменяются строковыми Id прямо в дереве JSON по постоянной таблице `LegacyHeroClasses` (1 — `warrior`, 2 — `archer`, 3 — `mage`; другой номер становится своим текстом, и [[SaveMapper]] ответит `UnknownClass`). Класс не целым числом — `Corrupted`.
4. Разбор в `SaveData`: неверный тип поля (строка вместо числа, дробное вместо целого, объект вместо списка) — `Corrupted`.
5. Обязательные поля (`SaveData.FindMissingRequired`) — `MissingField` с путём поля в тексте.

Неизвестные поля пропускаются. Имена сравниваются точно: `"Version"` — не `"version"`.

## Настройки JSON

Заданы в одном месте, в `SaveJsonContext` (`core/Save/SaveJsonContext.cs`). Это `JsonSerializerContext` с генерацией исходников: код (де)сериализации пишет генератор `System.Text.Json` при сборке, без рефлексии во время игры. Такой код не ломается при обрезке сборки (trimming) и AOT. Пакетов не нужно: `System.Text.Json` входит в стандартную библиотеку .NET.

## Точность чисел

`float` записывается кратчайшей строкой, которая читается обратно в то же число. Тест сверяет круговой проход по битам, в том числе `0.1f`, `1/3`, `float.MaxValue`, `float.Epsilon`.

## Тесты

`tests/Save/SaveSerializerTests.cs`: имена в camelCase, минимальное сохранение, неизвестные поля, точность `float`, NaN, битый JSON, неверные типы, неверная и более новая версия, каждое отсутствующее обязательное поле.
