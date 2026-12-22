---
tags: [класс]
---

# HealOnKillEffect

Эффект способности «Лечение за убийство» ([[HealOnKillDef]]). Класс `Game.Abilities.HealOnKillEffect : AbilityEffect`, файл `features/abilities/passive/HealOnKillEffect.cs`.

- Подключён — подписан на `RunCombatEvents.EnemyKilled` («при убийстве», [[События боя захода]]); отключён — отписан.
- На каждое убийство лечит героя на `HealPerKill = HealPerTake × TimesTaken` через `HealthComponent.Heal`: не выше максимума, мёртвого не лечит ([[HealthComponent]]).
- Открытый `float HealPerKill` — для проверок.

Повторное взятие отдельной работы не требует: лечение читает `TimesTaken` в момент убийства. Схема: [[Схема способностей]].
