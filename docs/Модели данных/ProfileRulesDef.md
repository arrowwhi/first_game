---
tags: [модель, ресурс]
---

# ProfileRulesDef

Правила профиля героя одним ресурсом: характеристики, уровни, ступени, рюкзак и магазин. Класс ресурса `Game.Shared.ProfileRulesDef : Resource`, файл `shared/ProfileRulesDef.cs`, помечен `[GlobalClass]`. Экземпляр: `data/progression/profile_rules.tres`. В сборку логики ресурс уходит записью [[ProfileRules]] через `ToSpec()`.

Читает его автозагрузка [[Session]] (поле `_profileRules` в `app/session.tscn`): из этих правил она создаёт новый профиль и восстанавливает сохранение. Класс лежит в `shared/` рядом с ресурсами, на которые ссылается. Из `features/` он ничего не использует, поэтому направление `app → features → shared` соблюдено.

## Поля

| Поле | Смысл |
|---|---|
| `Id` | имя файла без `.tres` |
| `Stats` | [[StatRulesDef]]: правила производных героя |
| `Levels` | [[LevelRulesDef]]: стоимость уровней, очки, стартовые основные |
| `Difficulty` | [[DifficultyRulesDef]]: ступени сложности |
| `BackpackCapacity` | ячеек в рюкзаке, по умолчанию `Backpack.DefaultCapacity` (20); не меньше 1 |
| `Shop` | [[ShopRulesDef]]: размер ассортимента и веса редкостей магазина |
| `Prices` | [[PriceRulesDef]]: цены магазина |

`ToSpec()` вызывает `ToSpec()` вложенных ресурсов и собирает [[ProfileRules]]. Если вложенный ресурс не задан (в том числе `Shop` или `Prices`), бросается `InvalidOperationException` с путём ресурса: в Core магазин необязателен, а у игрового профиля он есть всегда. Неверные числа дают исключения конструкторов Core. Запись создаётся заново при каждом вызове, а [[Session]] вызывает его один раз при запуске.

## Экземпляр

`data/progression/profile_rules.tres`:

| Поле | Значение |
|---|---|
| `Stats` | `data/stats/hero_stat_rules.tres`, тот же файл, что у героя в `hero.tres` ([[HeroDef]]) |
| `Levels` | `data/progression/level_rules.tres` |
| `Difficulty` | `data/difficulty/difficulty_rules.tres` |
| `BackpackCapacity` | 20 (`DESIGN.md`, раздел 9) |
| `Shop` | `data/progression/shop_rules.tres` |
| `Prices` | `data/progression/price_rules.tres` |

## Связи

- Запись в Core: [[ProfileRules]], из неё собирается [[HeroProfile]].
- Читает [[Session]].
