---
tags: [класс]
---

# KnockbackEffect

Эффект способности ([[KnockbackDef]]). Класс `Game.Abilities.KnockbackEffect`, файл `features/abilities/melee/KnockbackEffect.cs`. Как работает: [[Отбрасывание]]. Схема: [[Схема способностей]].

Наследник [[WeaponAbilityEffect]]. Подключён — подписан на «при попадании оружием» (`RunCombatEvents.WeaponHit`, [[События боя захода]]). На попадание оружия ближнего боя, которое в руках героя, находит врага по характеристикам цели (`FindEnemy`) и вешает на него [[KnockbackStatus]]: скорость `Speed` в направлении от героя к врагу, `Duration` секунд.

`static bool CanKnockBack(Enemy)` — можно ли отбросить: жив, не босс (`Def is BossDef`), не в рывке (`DashState`). Её же проверяет [[KnockbackStatus]] каждый кадр. `KnockCount` — сколько отбросов за заход (для проверок).
