---
tags: [класс]
---

# RicochetEffect

Эффект способности ([[RicochetDef]]). Класс `Game.Abilities.RicochetEffect`, файл `features/abilities/ranged/RicochetEffect.cs`. Как работает: [[Рикошет]]. Схема: [[Схема способностей]].

Наследник [[WeaponAbilityEffect]]. Подключён — подписан на «снаряд выпущен». Снаряду дальнобойного оружия в руках ставит `Projectile.SetRicochet(Bounces, Radius)`; обе стрелы раздвоения тоже.
