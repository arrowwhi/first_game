---
tags: [класс]
---

# SplitArrowEffect

Эффект способности «Раздвоение стрелы» ([[SplitArrowDef]]). Класс `Game.Abilities.SplitArrowEffect : AbilityEffect`, файл `features/abilities/passive/SplitArrowEffect.cs`.

Подключён — подписан на `RunCombatEvents.ShotFired` («при выстреле», [[События боя захода]]); отключён — отписан. На каждый обычный выстрел дальнобойного оружия выпускает вторую стрелу через оружие. Как именно: [[Раздвоение стрелы]].

Логика перенесена из [[RunAbilitiesController]] без изменений поведения. Схема: [[Схема способностей]].
