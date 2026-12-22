---
tags: [класс]
---

# BurningGroundEffect

Эффект механического усиления ([[BurningGroundDef]]). Класс `Game.Abilities.BurningGroundEffect : UpgradeEffect<FireballEffect>`, файл `features/abilities/upgrades/BurningGroundEffect.cs`.

- Подключение: подписка на `FireballEffect.Exploded(position, radius)` эффекта применяемой ([[FireballEffect]]); отключение — отписка (эффект применяемой живёт весь заход, усиление может отключиться раньше).
- Что делает: на каждый взрыв ставит в ту же точку `Strikes` ударов [[AreaStrike]] в `Context.ProjectileParent` с задержками `Interval × i`, радиус `radius × RadiusFactor`, урон `Damage` типа Magic. Задержку отсчитывает сам удар, таймеров нет.

Базовый — [[UpgradeEffect]]. Как работает: [[Усиления применяемых]].
