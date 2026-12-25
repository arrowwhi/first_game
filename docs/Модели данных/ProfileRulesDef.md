---
tags: [модель, ресурс]
---

# ProfileRulesDef

Правила профиля героя одним ресурсом: характеристики, уровни, ступени, рюкзак, магазин и классы героя. Класс ресурса `Game.Shared.ProfileRulesDef : Resource`, файл `shared/ProfileRulesDef.cs`, помечен `[GlobalClass]`. Экземпляр: `data/progression/profile_rules.tres`. В сборку логики ресурс уходит записью [[ProfileRules]] через `ToSpec()`.

Читает его автозагрузка [[Session]] (поле `_profileRules` в `app/session.tscn`): из этих правил она создаёт новый профиль (`HeroProfile.CreateNew`) и восстанавливает сохранение. Тот же файл у [[Main]] в поле `_defaultProfileRules`: профиль по умолчанию, когда автозагрузки нет. Класс лежит в `shared/` рядом с ресурсами, на которые ссылается. Из `features/` он ничего не использует, поэтому направление `app → features → shared` соблюдено.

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
| `Classes` | классы героя ([[HeroClassDef]]) в порядке показа в меню и лагере (шаг 13) |
| `DefaultClass` | класс по умолчанию (Id из `Classes`, [[HeroClassId]]): прямой запуск захода, запасной профиль, старые сохранения без оружия и щита |
| `OwnClassItemChance` | шанс своего класса среди классовых баз в добыче и магазине, 0–1 |
| `StartingRarity` | группа «Стартовые предметы»: редкость стартовых предметов всех классов ([[Rarity]] числом), по умолчанию Common |
| `StartingItemLevel` | уровень стартовых предметов, по умолчанию 1 |

Id баз стартового набора лежат в самих классах ([[HeroClassDef]]); до шага 13 здесь были общие `StartingWeapon1`, `StartingWeapon2` и `StartingShield`. `FindClass(класс)` ищет ресурс класса (его читают [[Session]] и экраны за названием).

`ToSpec()` вызывает `ToSpec()` вложенных ресурсов и собирает [[ProfileRules]] со списком [[HeroClassSpec]] (`ClassSpecs()`; пустые Id стартовых предметов пропускаются). Есть ли такие базы, проверяет `HeroProfile.CreateNew` по справочнику: неизвестный Id даёт понятное исключение при новой игре. Если вложенный ресурс не задан (в том числе `Shop` или `Prices`), бросается `InvalidOperationException` с путём ресурса: в Core магазин необязателен, а у игрового профиля он есть всегда. Неверные числа дают исключения конструкторов Core. Запись создаётся заново при каждом вызове, а [[Session]] вызывает его один раз при запуске.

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
| `Classes` | `data/classes/warrior.tres`, `archer.tres`, `mage.tres` |
| `DefaultClass` | `warrior` |
| `OwnClassItemChance` | 0,7 (`DESIGN.md`, раздел 6.6) |
| `StartingRarity`, `StartingItemLevel` | 1 (Common), 1 |

## Связи

- Запись в Core: [[ProfileRules]], из неё собирается [[HeroProfile]].
- Читает [[Session]], [[Main]], [[ItemDataCheck]]. Как используются стартовые предметы: [[Герой на профиле]], [[Классы героя]].
