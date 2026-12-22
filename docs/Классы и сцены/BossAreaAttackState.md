---
tags: [класс]
---

# BossAreaAttackState

Серия ударов по площади за один каст. `Game.Enemies.BossAreaAttackState : AreaAttackState` ([[AreaAttackState]]), `[GlobalClass]`, файл `features/enemies/boss/BossAreaAttackState.cs`. Узел `StateMachine/AreaAttack` в сцене [[SkeletonBoss]].

Общий [[AreaAttackState]] мага ставит один круг в начале активной фазы. Наследник растягивает активную фазу и ставит ещё круги через равные промежутки, каждый — в точку, где цель стоит в момент его появления. Общий код мага не правился: класс не `sealed`, нужные методы виртуальные.

- **Число кругов** выбирается в начале каста: `AreaSeriesCount` (3), во второй фазе босса `AreaSeriesCountEnraged` (5) ([[BossDef]] `IsEnraged`).
- **Активная фаза:** `AreaActiveTime + (кругов − 1) × AreaSeriesInterval`, всё делится на скорость атаки. Первый круг — в её начале (`base.OnActiveStarted`), следующие — через `AreaSeriesInterval` (0,45 с). Босс в активной фазе доворачивается к цели.
- **Стойка после серии** — `AreaCooldown` (1,2 с, не меньше `AreaDelay`): последний круг срабатывает, пока босс стоит. Частоту кастов держит не она, а [[BossChaseState]] (`AreaRecastDelay`).
- **Прерывание:** смерть или пропажа цели посреди серии — новых кругов нет, уже поставленные срабатывают сами ([[AreaStrike]]).
- **Щит:** зона круга `Unblockable`, щит героя её не держит ([[Блок щитом]]).

Остальное — как у [[AreaAttackState]]: числа через [[IAreaAttackDef]] (у босса их отдаёт [[BossDef]]), круг — сцена `AreaScene` (у босса зелёная `boss_area_strike.tscn`), клип `_animation` (у босса `Spellcast_Raise`). Для проверок: `SeriesCount` (кругов в текущем касте), `StrikesPlaced` и `LastStrike` от базы.

Связи: [[Приёмы босса]].
