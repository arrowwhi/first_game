---
tags: [класс]
---

# PierceEffect

Эффект способности ([[PierceDef]]). Класс `Game.Abilities.PierceEffect`, файл `features/abilities/ranged/PierceEffect.cs`. Как работает: [[Пробивание насквозь]]. Схема: [[Схема способностей]].

Наследник [[WeaponAbilityEffect]]. Подключён — подписан на «снаряд выпущен» (`RunCombatEvents.ProjectileLaunched`). Снаряду дальнобойного оружия в руках ставит `Projectile.SetPierce(ExtraTargets)`. Событие приходит на каждый снаряд, в том числе вторую стрелу [[Раздвоение стрелы|раздвоения]], поэтому пробивают обе.
