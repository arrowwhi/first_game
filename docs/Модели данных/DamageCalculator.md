---
tags: [модель]
---

# DamageCalculator

Формула урона одного удара. Статический класс `Game.Core.Combat.DamageCalculator`, файл `core/Combat/DamageCalculator.cs`.

## Что в нём

```csharp
DamageResult Calculate(float weaponDamage, WeaponType weaponType,
                       StatBlock attacker, StatBlock target,
                       CombatRules rules, Random rng);

StatId PowerStat(WeaponType weaponType);
```

- `Calculate` считает урон по формуле из заметки [[Расчёт урона]].
- С `alwaysCritical: true` удар критический при любом шансе; бросок генератора всё равно делается, чтобы последовательность с тем же зерном не сдвигалась.
- `PowerStat` отвечает, какая характеристика усиливает оружие этого типа ([[WeaponType]]).

Читает у атакующего [[StatBlock]] `*Power`, `CritChance` и `DamageBonus` (итоговый множитель `1 + DamageBonus` после крита, до брони; шаг 9), у цели `Armor`; числа формулы берёт из [[CombatRules]].

## Случайность

Шанс критического удара бросается через переданный `System.Random`, а не через генератор движка (правило из `CLAUDE.md`). Из `rng` берётся ровно одно число на каждый вызов, даже при шансе 0 или 1: при одном зерне последовательность ударов воспроизводится.

## DamageResult

Итог удара, запись-значение в том же файле:

```csharp
public readonly record struct DamageResult(float Amount, bool IsCritical);
```

| Поле | Смысл |
|---|---|
| `Amount` | сколько снять здоровья, не меньше 0 |
| `IsCritical` | был ли удар критическим (пригодится для эффектов и цифр урона) |

`record struct` копируется целиком и не живёт в куче, как обычная `struct` в C++.

## Связи

Вызывает [[HitboxComponent]] на каждое попадание: и меч героя, и удар врага ([[Урон через зоны]]). `IsCritical` уходит в сигнал `HitLanded`.

## Тесты

`tests/Combat/DamageCalculatorTests.cs`; итоговый множитель — `tests/Combat/DamageBonusTests.cs`: без модификатора урон прежний, +1 удваивает удар меча при Силе 10 и любого типа оружия, крит и броня считаются как раньше, множитель не уходит ниже нуля.
