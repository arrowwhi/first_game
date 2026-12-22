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

## Где хранится

- Поле `Type` ресурса [[WeaponDef]] (шаг 5), в `.tres` числом: у `data/weapons/sword.tres` — 1.
- Поле `WeaponType` зоны атаки [[HitboxComponent]]: оружие пишет его из `WeaponDef.Type` в начале удара, снаряд — из `ProjectileLaunch.WeaponType`.
- Поле `WeaponType` записи [[ItemBaseSpec]] (тип базы предмета-оружия).
