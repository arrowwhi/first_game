---
tags: [класс, сцена]
---

# ItemDataCheck

Проверочная сцена данных предметов: грузит базу предметов и таблицы добычи, проверяет их и выходит. Класс `Game.Items.ItemDataCheck` наследует `Node`. В игру не входит, окна и узлов мира нет.

- Скрипт: `features/items/ItemDataCheck.cs`
- Сцена: `features/items/item_data_check.tscn`

Лежит в `items/`: ей нужны только ресурсы предметов, правила характеристик героя (`shared/`) и Core, герой и враги — нет.

Запуск:

```bash
godot-mono --headless --path . res://features/items/item_data_check.tscn
```

Код выхода 0 — всё прошло, 1 — есть провалы. Последняя строка журнала — `ItemDataCheck: OK` или `ItemDataCheck: провалов N`; каждый провал — `GD.PushError` с описанием.

## Что проверяет

Каждый шаг ловит свои исключения, поэтому провал одного не скрывает остальные. Исключение из конструктора записи Core (неверные данные) считается провалом.

1. **Id и имена файлов.** У базы данных, каждой базы, каждого бонуса (из всех наборов, каждый ресурс один раз) и каждой таблицы `Id` равен имени файла (`ResourcePath`) и не повторяется внутри своего вида. По Id каждой записи базы `TryGetBaseDef` находит тот же ресурс; у оружия есть `Weapon`, у щита — `Shield`.
2. **Записи и генератор.** Все записи строятся; каждый из восьми наборов не пуст и без повторов Id. На зерне `_seed` генератор проходит по каждой базе × каждой редкости × уровням 1…`_maxLevel`; у предмета столько бонусов, сколько даёт редкость (или весь набор), все значения конечные. В журнал — пример эпического предмета уровня 1 и уровня `_maxLevel` по каждой базе.
3. **Круг сохранения.** Все предметы шага 2 кладутся в рюкзак профиля ([[HeroProfile]]), профиль проходит `SaveMapper.Capture → SaveSerializer.ToJson → TryFromJson → SaveMapper.Restore` со справочником `BuildCatalog()` ([[ItemDatabaseDef]]). Загрузка без ошибок и без предупреждений, предметы совпадают по базе, уровню, редкости и бонусам (значения `float` точно). Уровни и ступени профиля — подмостки (одна ступень, бесплатные уровни): к предметам они отношения не имеют.
4. **Таблицы добычи.** Каждая таблица бросается `_lootRolls` раз на зерне `_seed`; на каждый выпавший предмет — `PickBase` и `Generate` (полная цепочка выпадения). Золото в диапазоне; новый генератор с тем же зерном даёт тот же первый бросок; при шансе предмета 1 предмет есть в каждом броске. У `elite_enemy` и `boss` шанс предмета должен быть 1; средняя редкость и среднее золото растут: обычный монстр < усиленный < босс. В журнал — средние и доли по каждой таблице.
5. **Карта добычи, подбор и усиления** (шаг 9). У карты [[LootTableMapDef]] и правил [[PickupRulesDef]] `Id` равен имени файла; карта без ошибок `Validate()` (в том числе без повтора Id врага), неизвестный и пустой Id ведут к одной таблице по умолчанию; числа подбора положительные, доли зелий в (0, 1]. Список усилений берётся из самой сцены `loot_controller.tscn` (через `SceneState`, без создания узла): Id = имя файла, ровно одно усиление на каждый вид [[BuffKind]], `ToSpec()` строится. В журнал — строки карты и состав усилений.

## Настройки (`[Export]`)

| Поле | В сцене | Смысл |
|---|---|---|
| `_database` | `data/items/item_database.tres` | [[ItemDatabaseDef]] |
| `_commonTable`, `_eliteTable`, `_bossTable` | `data/loot/common_enemy.tres`, `elite_enemy.tres`, `boss.tres` | [[LootTableDef]] |
| `_heroStatRules` | `data/stats/hero_stat_rules.tres` | правила характеристик профиля для круга сохранения |
| `_seed` | 12345 | зерно всех бросков |
| `_maxLevel` | 10 | уровни предметов 1…10 |
| `_lootRolls` | 5000 | бросков на таблицу |
| `_lootMap` | `data/loot/loot_map.tres` | [[LootTableMapDef]] |
| `_pickupRules` | `data/loot/pickup_rules.tres` | [[PickupRulesDef]] |
| `_lootControllerScene` | `features/items/loot_controller.tscn` | откуда брать список усилений ([[BuffDef]]) |

## Пример сводки

```
sword ур. 10 Epic: урон 47; melee_power +0,11, strength +4,013, crit_chance +0,024
wooden_shield ур. 10 Epic: прочность 23,5, угол блока 120°; armor +6,586, max_health +27,021, strength +4,162
leather_boots ур. 10 Epic: броня 7,05; move_speed +13,1%, agility +3,677, max_health +33,06
сгенерировано 360 предметов: 9 баз × 4 редкости × 10 уровней
сохранено и загружено 360 предметов, JSON 83455 символов, предупреждений 0
common_enemy: 5000 бросков; золото в среднем 2,01; зелье здоровья 4,9%, маны 4,5%, усиление 3%, предмет 2,8% (Common 73,9%, Uncommon 24,6%, Rare 1,4%, Epic 0%)
elite_enemy: 5000 бросков; золото в среднем 11,55; …, предмет 100% (Common 29,4%, Uncommon 45,7%, Rare 19,7%, Epic 5,2%)
boss: 5000 бросков; золото в среднем 50,05; …, предмет 100% (Common 0%, Uncommon 29,4%, Rare 51,2%, Epic 19,4%)
--- Карта добычи, подбор и усиления
враг skeleton_minion → common_enemy
враг skeleton_warrior → common_enemy
враг elite_warrior → elite_enemy
по умолчанию → common_enemy
усиление double_damage: DoubleDamage, 10 с, MeleePower Flat +1, RangedPower Flat +1, MagicPower Flat +1
усиление speed: Speed, 10 с, MoveSpeed Percent +0,5
ItemDataCheck: OK
```

## Как проверено

Сцена прошла на данных ветки («OK», код 0). Порча данных ловится: `Id = "armour"` в `armor.tres` и шанс предмета 0,9 у босса дали два провала с понятным текстом и «провалов 2».

## Связи

- Проверяет [[ItemBaseDef]], [[AffixDef]], [[ItemDatabaseDef]], [[LootTableDef]], [[LootTableMapDef]], [[PickupRulesDef]], [[BuffDef]], [[LootRoller]], [[ItemGenerator]], [[SaveMapper]], [[SaveSerializer]].
- Как работает добыча: [[Добыча с монстров]].
