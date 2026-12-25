---
tags: [модель, ресурс]
---

# EndlessRulesDef

Числа бесконечного режима (шаг 14; `DESIGN.md` §3.1). Класс ресурса `Game.Run.EndlessRulesDef : Resource`, файл `features/run/EndlessRulesDef.cs`, `[GlobalClass]`. Уровень ссылается на него полем `LevelDef.Endless` ([[LevelDef]]). В Core уходит через `ToSpec()` как [[EndlessRulesSpec]]; правила по глубине считает [[EndlessRules]] ([[Сложность по глубине]]). Во время игры только читается.

## Поля

Все поля [[EndlessRulesSpec]] один к одному.

| Поле | Тип | Смысл |
|---|---|---|
| `Id` | строка | имя файла без `.tres` |
| `Enemies` | `Array<EndlessEnemyDef>` | враги режима: сцена, цена, глубина, роль ([[EndlessEnemyDef]]); порядок важен для повторяемости |
| `FirstRoomBudget` | int | бюджет цены врагов первой комнаты |
| `BudgetPerRoom` | int | прирост бюджета за комнату |
| `MaxEnemiesPerRoom` | int | потолок врагов в комнате |
| `BossPeriod` | int | каждая N-я комната с боссом; 0 — боссов нет |
| `EliteFromDepth` | int | глубина появления элиты |
| `RoomsPerTier` | int | комнат на ступень сложности |
| `HealthGrowthPastLastTier`, `DamageGrowthPastLastTier` | float | рост множителей за комнату с первой комнаты последней ступени |
| `GroupDelay`, `SpawnInterval` | с | задержка между группами и шаг внутри группы |
| `ExitCountWeights` | `Array<float>` | веса 1, 2 и 3 выходов (для [[RoomPlanner]]) |

## Методы

- `EndlessRulesSpec ToSpec()` — Id врагов читается из сцен (`EndlessEnemyDef.ReadEnemyId`: копия сцены создаётся и сразу удаляется). Пустой элемент или сцена без `Enemy` и `EnemyDef` дают запись с пустым Id — её отвергает проверка Core.
- `Array<string> Validate(DifficultyRulesDef difficulty)` — ошибки данных текстом, для сценариев (ступени — ресурсом).
- `IReadOnlyList<string> FindErrors(DifficultyRules difficulty)` — то же для C#: сцены врагов и `EndlessRules.Validate` (цены, глубины, роли, бюджет, босс, монотонность ступеней, веса выходов).

[[RunController]] при постройке правил (`SetupEndless`) зовёт `ToSpec` и проверку Core сам, ошибки показывает при `StartRun`.

## Экземпляр

`data/levels/endless/endless_rules.tres` (черновые числа, баланс правит фаза 4):

| Враг | Цена | Глубина | Роль |
|---|---|---|---|
| `skeleton_minion` | 1 | 1 | обычный |
| `skeleton_warrior` | 2 | 2 | обычный |
| `skeleton_archer` | 2 | 3 | обычный |
| `skeleton_mage` | 3 | 4 | обычный |
| `elite_warrior` | 6 | 1 (элита — с `EliteFromDepth`) | элита |
| `skeleton_boss` | 12 | 1 | босс |

`FirstRoomBudget` 4, `BudgetPerRoom` 2, `MaxEnemiesPerRoom` 14, `BossPeriod` 10, `EliteFromDepth` 5, `RoomsPerTier` 6 (пять ступеней — последняя с 25-й комнаты), рост 1,05 (здоровье) и 1,04 (урон), `GroupDelay` 2 с, `SpawnInterval` 0,6 с, веса выходов `[1, 2, 1]`. На него ссылаются оба бесконечных уровня, `endless` и `endless_stub`.

## Связи

- Враг режима: [[EndlessEnemyDef]]. Запись и правила Core: [[EndlessRulesSpec]], [[EndlessRules]].
- Уровень: [[LevelDef]]. Заход: [[RunController]]. Общий список моделей: [[Модели данных]].
