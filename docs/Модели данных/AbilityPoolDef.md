---
tags: [модель, ресурс]
---

# AbilityPoolDef

Набор способностей захода. Класс ресурса `Game.Abilities.AbilityPoolDef : Resource`, файл `features/abilities/AbilityPoolDef.cs`, помечен `[GlobalClass]`. Экземпляр `data/abilities/ability_pool.tres`.

Явный список, а не сканирование папки (`CLAUDE.md`, «Данные», правило 5). Порядок важен: от него зависит, какое предложение даст выборка при одном зерне.

| Поле | Тип | Смысл |
|---|---|---|
| `Id` | строка | имя файла без `.tres` |
| `Abilities` | `Array<AbilityDef>` | способности по порядку ([[AbilityDef]] и наследники) |

`ToPool()` — набор для Core ([[AbilityPool]]): пустые элементы пропускаются, повтор `Id` или неверная ссылка усиления — исключение `AbilityPool`.

В `ability_pool.tres`: `fireball`, `crit_chance`, `split_arrow`.

Читает [[RunAbilitiesController]] (поле `_pool`, в `run.tscn` и [[AbilityTest]] задан `ability_pool.tres`).
