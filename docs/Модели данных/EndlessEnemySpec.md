---
tags: [модель]
---

# EndlessEnemySpec

Враг, которого может прислать бесконечный режим. Запись `Game.Core.Progression.EndlessEnemySpec`, файл `core/Progression/EndlessEnemySpec.cs`. Лежит в списке [[EndlessRulesSpec]]`.Enemies`.

```csharp
public sealed record EndlessEnemySpec(string EnemyId, int Cost, int MinDepth, EndlessEnemyRole Role);
```

| Поле | Смысл |
|---|---|
| `EnemyId` | Id врага ([[EnemyDef]]`.Id`); по нему слой Godot находит сцену. Не пустой, в списке не повторяется: по нему же собираются группы ([[EncounterGroup]]) |
| `Cost` | цена из бюджета комнаты ([[EndlessRules]]`.BudgetAt`), больше нуля. Цена босса вычитается из бюджета его комнаты |
| `MinDepth` | глубина, с которой враг может появиться, не меньше 1 |
| `Role` | роль, [[EndlessEnemyRole]] |

Конструктор ничего не проверяет: проверка — [[EndlessRules]]`.Validate`. Как враг попадает в комнату — [[Сложность по глубине]].
