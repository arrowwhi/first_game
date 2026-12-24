---
tags: [модель]
---

# EndlessEnemyRole

Роль врага в бесконечном режиме. Перечисление `Game.Core.Progression.EndlessEnemyRole`, файл `core/Progression/EndlessEnemyRole.cs`. Числа явные: в `.tres` хранится число, значения не переставляются и не переиспользуются.

| Имя | Число | Когда появляется |
|---|---|---|
| `Regular` | 1 | обычный враг |
| `Elite` | 2 | элита, с глубины [[EndlessRulesSpec]]`.EliteFromDepth` (в 14.A2) |
| `Boss` | 3 | босс, в каждой `BossPeriod`-й комнате ([[EndlessRules]]`.IsBossRoom`) |

Связанные: [[EndlessEnemySpec]].

## Тесты

`tests/Progression/EndlessRulesTests.cs`: числа.
