---
tags: [модель]
---

# SaveFileNames

Имена служебных файлов рядом с сохранением. Класс `Game.Core.Save.SaveFileNames`, файл `core/Save/SaveFileNames.cs`. Здесь только строки, с диском работает [[Session]].

```csharp
public static class SaveFileNames
{
    public const string TempSuffix = ".tmp";
    public const string CorruptMarker = ".corrupt-";

    public static string TempName(string fileName);
    public static string CorruptCopyName(string fileName, DateTime time, int attempt = 0);
}
```

| Метод | Пример |
|---|---|
| `TempName("save.json")` | `save.json.tmp` |
| `CorruptCopyName("save.json", 22.12.2026 14:30:05)` | `save.corrupt-20261222-143005.json` |
| `CorruptCopyName("save.json", …, 2)` | `save.corrupt-20261222-143005-2.json` |
| `CorruptCopyName("save", …)` | `save.corrupt-20261222-143005` |

- Расширение остаётся последним, чтобы копия открывалась как JSON. Переносится только последнее расширение: `my.save.json` даёт `my.save.corrupt-….json`.
- Время форматируется без двоеточий (`yyyyMMdd-HHmmss`) и с `InvariantCulture`.
- Пустое имя или имя с папкой (`/` или `\`) дают `ArgumentException`, отрицательная попытка — `ArgumentOutOfRangeException`.
- Если имя занято, вызывающий повторяет вызов с `attempt` 1, 2, …

> [!warning] Черновик
> Формат имени и точность до секунды выбраны без требований из `DESIGN.md`.

Как используется: [[Сохранение и загрузка]].

## Тесты

`tests/Save/SaveFileNamesTests.cs`.
