---
tags: [модель, ресурс]
---

# TierDef

Параметры одной ступени сложности. Класс ресурса `Game.Shared.TierDef : Resource`, файл `shared/TierDef.cs`, помечен `[GlobalClass]`. В сборку логики уходит записью [[TierSpec]] через `ToSpec()`.

Своего файла у ресурса нет: это вложенный подресурс в `difficulty_rules.tres` ([[DifficultyRulesDef]]). Поэтому нет и поля `Id`, как у [[WaveGroupDef]] и [[DerivedStatRuleDef]]: номер ступени задаёт её место в списке. Класс назван `TierDef`, а не `TierSpecDef`: `*Def` — ресурс, `*Spec` — его запись в Core.

## Поля

| Поле | По умолчанию | Смысл |
|---|---|---|
| `EnemyHealthMultiplier` | 1 | множитель здоровья монстров; больше 0 |
| `EnemyDamageMultiplier` | 1 | множитель урона монстров; больше 0 |
| `CommonWeight`, `UncommonWeight`, `RareWeight`, `EpicWeight` | 1, 0, 0, 0 | веса редкостей добычи (группа «Веса редкостей добычи»); не меньше 0, хотя бы один больше 0 |

Веса заданы отдельными полями, а не словарём, как в [[LootTableDef]]. `ToSpec()` создаёт [[TierSpec]], неверные числа дают исключение конструктора.

## Связи

- Подресурс [[DifficultyRulesDef]]. Запись в Core: [[TierSpec]]. Как работает: [[Ступени сложности]].
