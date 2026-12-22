---
tags: [класс]
---

# ProtectiveFlashEffect

Эффект механического усиления ([[ProtectiveFlashDef]]). Класс `Game.Abilities.ProtectiveFlashEffect : UpgradeEffect<HealEffect>`, файл `features/abilities/upgrades/ProtectiveFlashEffect.cs`.

- Подключение: подписка на `HealEffect.Healed(amount)` эффекта применяемой ([[HealEffect]]); отключение — отписка (эффект применяемой живёт весь заход, усиление может отключиться раньше).
- Что делает: на каждое лечение `Hero.Health.InvulnerableFor(InvulnerableTime)` ([[HealthComponent]]): уже идущую неуязвимость не укорачивает.

Базовый — [[UpgradeEffect]]. Как работает: [[Усиления применяемых]].
