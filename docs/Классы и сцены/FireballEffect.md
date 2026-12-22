---
tags: [класс]
---

# FireballEffect

Эффект огненного шара ([[FireballDef]]). Класс `Game.Abilities.FireballEffect : ActiveAbilityEffect`, файл `features/abilities/active/FireballEffect.cs`.

| Член | Значение |
|---|---|
| `ManaCost` | `FireballDef.ManaCost` |
| `Cooldown` | `FireballDef.Cooldown` |
| `CanActivate()` | `false` и ошибка в журнале, если в ресурсе не задана сцена снаряда или взрыва |
| `Activate()` | создаёт [[FireballProjectile]] в `Context.ProjectileParent` ([[AbilityContext]]) и запускает с оси героя на высоте прицела в точку прицела, не дальше `MaxRange`; без прицела — вперёд на всю дальность |

Ману и перезарядку ведёт [[RunAbilitiesController]]. Логика перенесена из контроллера без изменений поведения. Как работает способность: [[Огненный шар]]. Схема: [[Схема способностей]].
