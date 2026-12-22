---
tags: [класс]
---

# WhirlwindEffect

Эффект вихря клинков ([[WhirlwindDef]]). Класс `Game.Abilities.WhirlwindEffect : ActiveAbilityEffect`, файл `features/abilities/active/WhirlwindEffect.cs`.

| Член | Значение |
|---|---|
| `ManaCost`, `Cooldown` | из ресурса, с усилениями ([[ActiveAbilityEffect]]) |
| `Damage` | `Damage` ресурса × множитель силы |
| `Radius` | `Radius` ресурса × множитель площади |
| `CanActivate()` | `false` и ошибка в журнале, если не задана `StrikeScene` |
| `Activate()` | `Strike(0, 1)`, затем событие `Spun` |
| `AreaStrike? Strike(float delay, float damageFactor)` | удар по площади вокруг героя: [[AreaStrike]] дочерним узлом героя (идёт вместе с ним), тип урона Melee, маска зон врагов. Зовёт и «Двойной оборот» |
| `event Action? Spun` | вихрь применён — слушает [[DoubleSpinEffect]] |

Как работает: [[Вихрь клинков]]. Схема: [[Схема способностей]].
