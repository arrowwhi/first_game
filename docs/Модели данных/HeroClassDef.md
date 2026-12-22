---
tags: [модель, ресурс]
---

# HeroClassDef

Класс героя в данных: имя для интерфейса, слот щита, стартовый набор и приём на ПКМ. Ресурс `Game.Shared.HeroClassDef` (`[GlobalClass]`), файл `shared/HeroClassDef.cs`. Лежит в `shared/`, а не в фиче: его читают и правила профиля ([[ProfileRulesDef]]), и меню, и лагерь, и подсказка предмета. Экземпляры — `data/classes/*.tres`, список — `ProfileRulesDef.Classes`.

| Поле | Смысл |
|---|---|
| `Id` | имя файла без расширения: `warrior`, `archer`, `mage` |
| `Class` | [[HeroClass]], в `.tres` числом |
| `DisplayName` | название в меню, лагере и подсказке: «Воин», «Лучник», «Маг» |
| `HasShieldSlot` | есть ли у класса щит |
| `StartingWeapon1`, `StartingWeapon2`, `StartingShield` | Id баз стартового набора; пусто — места в наборе нет |
| `SecondaryMove` (группа «Приём на ПКМ», шаг 13) | приём на ПКМ ([[HeroMoveDef]]): ресурс из `data/moves/`; пусто — ПКМ ничего не делает. В [[HeroClassSpec]] не входит: Core приёмов не знает, ставит его герою [[Main]] ([[Приёмы на ПКМ]]) |

`Title` — `DisplayName`, а если он пуст, то `Id`. `ToSpec(rarity, level)` собирает [[HeroClassSpec]]; редкость и уровень стартовых предметов общие для всех классов и приходят из [[ProfileRulesDef]] (`StartingRarity`, `StartingItemLevel`).

| Файл | Класс | Щит | Набор | Приём на ПКМ |
|---|---|---|---|---|
| `warrior.tres` | 1 | есть | меч, деревянный щит | `shield_block.tres` |
| `archer.tres` | 2 | нет | лук | `dodge_roll.tres` |
| `mage.tres` | 3 | нет | посох | `barrier.tres` |

Второе место оружия у всех пустое: второе оружие класса (топор, арбалет) — план этапа 2 шага 13, посох метеора маг находит в добыче.

Проверка данных: [[ItemDataCheck]] (шаг «Классы героя»). Как работает: [[Классы героя]].
