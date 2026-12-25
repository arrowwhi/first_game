---
tags: [модель]
---

# EndlessEnemyRole

Роль врага в бесконечном режиме. Перечисление `Game.Core.Progression.EndlessEnemyRole`, файл `core/Progression/EndlessEnemyRole.cs`. Числа явные: в `.tres` хранится число, значения не переставляются и не переиспользуются.

| Имя | Число | Когда появляется |
|---|---|---|
| `Regular` | 1 | обычный враг |
| `Elite` | 2 | элита, с глубины [[EndlessRulesSpec]]`.EliteFromDepth` и не раньше своей `MinDepth` |
| `Boss` | 3 | босс, ровно один в каждой `BossPeriod`-й комнате ([[EndlessRules]]`.IsBossRoom`), в других комнатах не бывает |

Обычный (`Regular`) открыт всегда со своей `MinDepth`. Число вне перечисления — ошибка [[EndlessRules]]`.Validate`. Как роль влияет на состав комнаты — [[Сложность по глубине]].

Связанные: [[EndlessEnemySpec]].

## Тесты

`tests/Progression/EndlessRulesTests.cs`: числа, роль вне перечисления.
