---
tags: [класс]
---

# HealEffect

Эффект лечения ([[HealDef]]). Класс `Game.Abilities.HealEffect : ActiveAbilityEffect`, файл `features/abilities/active/HealEffect.cs`.

| Член | Значение |
|---|---|
| `ManaCost`, `Cooldown` | из ресурса, с усилениями ([[ActiveAbilityEffect]]) |
| `Amount` | `Amount` ресурса × множитель силы |
| `CanActivate()` | `false`, если здоровье полное (мана не тратится, перезарядка не идёт) |
| `Activate()` | `Health.Heal(Amount)` (не выше максимума), вспышка [[HealFlash]] дочерним узлом героя, событие `Healed` |
| `event Action<float>? Healed` | сколько здоровья реально вернулось — слушает [[ProtectiveFlashEffect]] |

Как работает: [[Лечение (способность)]].
