---
tags: [класс]
---

# ActiveUpgradeEffect

Эффект числового усиления ([[ActiveUpgradeDef]]). Класс `Game.Abilities.ActiveUpgradeEffect : UpgradeEffect<ActiveAbilityEffect>`, файл `features/abilities/upgrades/ActiveUpgradeEffect.cs`.

- Подключение: `TimesTaken` раз `target.Upgrades.Add(Param, PercentPerTake, this)` ([[ActiveUpgrades]]).
- Ещё одно взятие, пока подключён: ещё одна запись.
- Отключение: `target.Upgrades.RemoveBySource(this)`.

Что значит параметр (урон, радиус, перезарядка), решает эффект применяемой, а не усиление. Базовый — [[UpgradeEffect]]. Как работает: [[Усиления применяемых]].
