---
tags: [класс]
---

# DoubleSpinEffect

Эффект механического усиления ([[DoubleSpinDef]]). Класс `Game.Abilities.DoubleSpinEffect : UpgradeEffect<WhirlwindEffect>`, файл `features/abilities/upgrades/DoubleSpinEffect.cs`.

- Подключение: подписка на `WhirlwindEffect.Spun` эффекта применяемой ([[WhirlwindEffect]]); отключение — отписка (эффект применяемой живёт весь заход, усиление может отключиться раньше).
- Что делает: на каждое применение вихря зовёт `WhirlwindEffect.Strike(Delay, DamageFactor)`: второй удар вокруг героя с числами вихря.

Базовый — [[UpgradeEffect]]. Как работает: [[Усиления применяемых]].
