---
tags: [модель]
---

# SaveResult

Итог чтения или восстановления сохранения. Класс `Game.Core.Save.SaveResult<T>`, файл `core/Save/SaveResult.cs`. Используется как `SaveResult<SaveData>` ([[SaveSerializer]]`.TryFromJson`) и `SaveResult<HeroProfile>` ([[SaveMapper]]`.Restore`).

```csharp
public sealed class SaveResult<T> where T : class
{
    public T? Value { get; }
    public SaveError? Error { get; }
    public string? ErrorMessage { get; }
    public IReadOnlyList<SaveWarning> Warnings { get; }
    public bool IsSuccess { get; }
}
```

- Успех: `Value` не `null`, `Error` и `ErrorMessage` пусты, в `Warnings` то, что пришлось пропустить или поправить ([[SaveWarning]]).
- Ошибка: `Value == null`, `Error` — вид ([[SaveError]]), `ErrorMessage` — текст для журнала, `Warnings` пуст.
- `IsSuccess` помечен атрибутами для анализа `null`: после `if (result.IsSuccess)` компилятор знает, что `Value` не `null`.
- Создают результат только классы сохранения (фабрики `internal`).

> [!note] Выбор
> Ошибки формата и данных приходят значением, а не исключением (`SaveFormatException` не заведён). Исключения остаются только на ошибки вызова (`null` в аргументах).
