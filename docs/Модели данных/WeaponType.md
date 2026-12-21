---
tags: [модель]
---

# WeaponType

Тип оружия. Перечисление `Game.Core.Combat.WeaponType`, файл `core/Combat/WeaponType.cs`. Числа явные, не переставляются.

| Имя | Число | Усиливающая характеристика |
|---|---|---|
| `Melee` | 1 | `MeleePower` (от Силы) |
| `Ranged` | 2 | `RangedPower` (от Ловкости) |
| `Magic` | 3 | `MagicPower` (от Интеллекта) |

Соответствие типа и характеристики даёт `DamageCalculator.PowerStat(type)`, см. [[DamageCalculator]]. Как атакует каждый тип, описано в `DESIGN.md`, раздел 6.4.

## Что изменится

План: на шаге 5 тип оружия появится в `WeaponDef` и `WeaponSpec`. В `.tres` он будет храниться числом.
