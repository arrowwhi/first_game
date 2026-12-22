---
tags: [класс]
---

# WideSwingEffect

Эффект способности ([[WideSwingDef]]). Класс `Game.Abilities.WideSwingEffect`, файл `features/abilities/melee/WideSwingEffect.cs`. Как работает: [[Широкий замах]]. Схема: [[Схема способностей]].

Наследник [[WeaponAbilityEffect]]. Подключён — ставит `ArcScale` и `RangeScale` = 1 + доля × взятия на всех [[MeleeWeapon]] героя (оба слота) и повторяет это по `Hero.WeaponsChanged`: новое оружие в слоте получает множители сразу. Отключён — множители 1 и отписка. Числа: `ArcScale`, `RangeScale` (открытые, для проверок).
