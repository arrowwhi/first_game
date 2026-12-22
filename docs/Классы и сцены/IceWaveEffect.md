---
tags: [класс]
---

# IceWaveEffect

Эффект ледяной волны ([[IceWaveDef]]). Класс `Game.Abilities.IceWaveEffect : ActiveAbilityEffect`, файл `features/abilities/active/IceWaveEffect.cs`.

| Член | Значение |
|---|---|
| `ManaCost`, `Cooldown` | из ресурса, с усилениями ([[ActiveAbilityEffect]]) |
| `Damage`, `Radius`, `SlowDuration` | из ресурса × множители силы, площади и длительности |
| `SlowPercent` | доля замедления из ресурса (усилениями не меняется) |
| `CanActivate()` | `false` и ошибка в журнале, если не задана `StrikeScene` |
| `Activate()` | направление к точке прицела по горизонтали (без прицела — вперёд), [[AreaStrike]] в `Context.ProjectileParent` с центром на `Distance` впереди, тип урона Magic; на каждый `AreaStrike.Hit` — замедление цели |
| `event Action<StatsComponent>? EnemyChilled` | враг задет и замедлен — слушает [[FreezeEffect]] |

Замедление: `SlowStatus.Apply(target.Stats, this, −SlowPercent, SlowDuration)` — ключ сам эффект, поэтому повторная волна обновляет замедление ([[SlowStatus]], [[Замедление]]). Характеристики цели берутся из её зоны получения урона ([[HurtboxComponent]], `Stats`).

Как работает: [[Ледяная волна]].
