---
tags: [класс]
---

# FireballEffect

Эффект огненного шара ([[FireballDef]]). Класс `Game.Abilities.FireballEffect : ActiveAbilityEffect`, файл `features/abilities/active/FireballEffect.cs`.

| Член | Значение |
|---|---|
| `ManaCost`, `Cooldown` | `FireballDef.ManaCost`, `Cooldown` с усилениями ([[ActiveAbilityEffect]]) |
| `Damage` | `FireballDef.Damage` × множитель силы |
| `Radius` | `FireballDef.Radius` × множитель площади |
| `CanActivate()` | `false` и ошибка в журнале, если в ресурсе не задана сцена снаряда или взрыва |
| `Activate()` | создаёт [[FireballProjectile]] в `Context.ProjectileParent` ([[AbilityContext]]) с нынешними `Damage` и `Radius` и запускает с оси героя на высоте прицела в точку прицела, не дальше `MaxRange`; без прицела — вперёд на всю дальность |
| `event Action<Vector3, float>? Exploded` | шар взорвался: точка на полу и радиус взрыва. Пересылает сигнал снаряда `Exploded`; слушает [[BurningGroundEffect]] |

Ману и перезарядку ведёт [[RunAbilitiesController]]. Как работает способность: [[Огненный шар]]. Схема: [[Схема способностей]].
