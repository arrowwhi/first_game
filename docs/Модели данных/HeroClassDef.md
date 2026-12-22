---
tags: [модель, ресурс]
---

# HeroClassDef

Класс героя в данных: имя для интерфейса, слот щита и стартовый набор. Ресурс `Game.Shared.HeroClassDef` (`[GlobalClass]`), файл `shared/HeroClassDef.cs`. Лежит в `shared/`, а не в фиче: его читают и правила профиля ([[ProfileRulesDef]]), и меню, и лагерь, и подсказка предмета. Экземпляры — `data/classes/*.tres`, список — `ProfileRulesDef.Classes`.

| Поле | Смысл |
|---|---|
| `Id` | имя файла без расширения: `warrior`, `archer`, `mage` |
| `Class` | [[HeroClass]], в `.tres` числом |
| `DisplayName` | название в меню, лагере и подсказке: «Воин», «Лучник», «Маг» |
| `HasShieldSlot` | есть ли у класса щит |
| `StartingWeapon1`, `StartingWeapon2`, `StartingShield` | Id баз стартового набора; пусто — места в наборе нет |

`Title` — `DisplayName`, а если он пуст, то `Id`. `ToSpec(rarity, level)` собирает [[HeroClassSpec]]; редкость и уровень стартовых предметов общие для всех классов и приходят из [[ProfileRulesDef]] (`StartingRarity`, `StartingItemLevel`).

| Файл | Класс | Щит | Набор |
|---|---|---|---|
| `warrior.tres` | 1 | есть | меч, деревянный щит |
| `archer.tres` | 2 | нет | лук |
| `mage.tres` | 3 | нет | посох |

Второе место оружия у всех пустое: второе оружие класса (топор, арбалет) — план этапа 2 шага 13, посох метеора маг находит в добыче.

Проверка данных: [[ItemDataCheck]] (шаг «Классы героя»). Как работает: [[Классы героя]].
