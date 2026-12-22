---
tags: [класс]
---

# FreezeEffect

Эффект механического усиления ([[FreezeDef]]). Класс `Game.Abilities.FreezeEffect : UpgradeEffect<IceWaveEffect>`, файл `features/abilities/upgrades/FreezeEffect.cs`.

- Подключение: подписка на `IceWaveEffect.EnemyChilled(stats)` эффекта применяемой ([[IceWaveEffect]]); отключение — отписка (эффект применяемой живёт весь заход, усиление может отключиться раньше).
- Что делает: на каждого замедленного врага `SlowStatus.Apply(stats, this, −(1 − SlowPercent), FreezeTime)`: своё замедление поверх обычного, вместе ровно −100% ([[SlowStatus]], [[Замедление]]).

Базовый — [[UpgradeEffect]]. Как работает: [[Усиления применяемых]].
