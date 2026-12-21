---
tags: [модель]
---

# DifficultyTiers

Прогресс по ступеням сложности: какие ступени открыты на каждом уровне (арене). Класс `Game.Core.Progression.DifficultyTiers`, файл `core/Progression/DifficultyTiers.cs`.

```csharp
public sealed class DifficultyTiers
{
    public DifficultyTiers(DifficultyRules rules);
    public DifficultyTiers(DifficultyRules rules, IReadOnlyDictionary<string, int> highestByLevel);

    public DifficultyRules Rules { get; }
    public IReadOnlyDictionary<string, int> HighestByLevel { get; }
    public int HighestOverall { get; }

    public int HighestUnlocked(string levelId);
    public bool IsUnlocked(string levelId, int tier);
    public bool MarkCleared(string levelId, int tier);

    public event Action<string, int>? Unlocked;
}
```

| Член | Смысл |
|---|---|
| `HighestByLevel` | «Id уровня → высшая открытая ступень» для сохранения; уровней без записи нет |
| `HighestOverall` | высшая открытая ступень среди всех уровней; без записей — 1 |
| `HighestUnlocked(id)` | высшая открытая ступень уровня; без записи — 1 |
| `IsUnlocked(id, t)` | `1 ≤ t ≤ HighestUnlocked(id)` |
| `MarkCleared(id, t)` | ступень пройдена; `true`, если открылась следующая |
| `Unlocked(id, t)` | открылась ступень `t` уровня `id` |

- Id уровня — строка `LevelDef.Id` (`"level_01"`), пустая — `ArgumentException`.
- `MarkCleared` на неоткрытой ступени — `InvalidOperationException`; ступень вне `[1, MaxTier]` — `ArgumentOutOfRangeException`.
- Второй конструктор восстанавливает прогресс из сохранения, словарь копируется. Ступень меньше 1 — `ArgumentOutOfRangeException`.

> [!warning] Черновик: старое сохранение после смены баланса
> Если в новых [[DifficultyRules]] ступеней стало меньше, сохранённая ступень выше `MaxTier` обрезается до `MaxTier`, каждая запись по своему уровню. Старое сохранение открывается, прогресс остаётся на высшей ступени, которая есть.

Правила открытия: [[Ступени сложности]].

## Тесты

`tests/Progression/DifficultyTiersTests.cs`: открытие следующей, повторное прохождение, последняя ступень, восстановление, обрезка ступени выше `MaxTier`.
