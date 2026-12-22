---
tags: [модель, ресурс]
---

# StatModifierAbilityDef

Числовая пассивная способность: каждое взятие вешает на героя модификатор одной характеристики. Класс ресурса `Game.Abilities.StatModifierAbilityDef : AbilityDef`, файл `features/abilities/passive/StatModifierAbilityDef.cs`, `[GlobalClass]`. Эффект на заход — [[StatModifierEffect]].

Одна схема на все такие способности: новая числовая пассивная — новый `.tres`, без кода ([[Схема способностей]]).

## Поля

| Поле | Тип | По умолчанию | Смысл |
|---|---|---|---|
| `Stat` | [[StatId]] | 17 (`CritChance`) | какую характеристику меняет; в `.tres` числом |
| `ModifierKind` | `ModifierKind` | 1 (`Flat`) | прибавка (1) или доля (2), как у [[Modifier]] |
| `ValuePerTake` | `float` | 0 | значение модификатора за одно взятие |

Предел взятий (`MaxTakes`) и вес (`Weight`) — общие поля [[AbilityDef]].

## Экземпляры

Числа черновые.

| Файл | `Stat` | Вид | За взятие | `MaxTakes` | `Weight` | Кто читает характеристику |
|---|---|---|---|---|---|---|
| `crit_chance.tres` | 17 `CritChance` | Flat | +0,05 | 3 | 1 | формула урона ([[DamageCalculator]]) у оружия героя |
| `attack_speed.tres` | 16 `AttackSpeed` | Flat | +0,1 | 3 | 1 | [[Hero]] → `Weapon.AttackSpeed` обоих слотов и скорость клипа атаки |
| `max_health.tres` | 10 `MaxHealth` | Flat | +20 | 3 | 1 | [[StatsComponent]] → `HealthComponent.SetMaxHealth`: текущее растёт на ту же прибавку |
| `move_speed.tres` | 15 `MoveSpeed` | Percent | +0,08 | 3 | 1 | [[Hero]], каждый кадр бега |
| `armor.tres` | 14 `Armor` | Flat | +10 | 3 | 1 | формула урона цели: зона получения урона героя отдаёт его характеристики ([[HurtboxComponent]]) |
| `mana_regen.tres` | 13 `ManaRegen` | Flat | +1 | 3 | 1 | [[ManaComponent]], каждый кадр физики |
| `extra_life.tres` | 22 `ExtraLives` | Flat | +1 | 2 | 0,2 | [[Hero]]: запас жизней ([[Дополнительная жизнь и воскрешение]]) |

Броня +10 за взятие при `ArmorConstant` 100 ([[CombatRulesDef]]): после трёх взятий удар 10 снимает 7,7. Скорость бега — доля от базы 6 м/с: 6,48 → 6,96 → 7,44.

## Связи

- Эффект: [[StatModifierEffect]]. Базовый ресурс: [[AbilityDef]].
- Список способностей набора: [[Выбор способности]].
