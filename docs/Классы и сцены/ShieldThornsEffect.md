---
tags: [класс]
---

# ShieldThornsEffect

Эффект способности ([[ShieldThornsDef]]). Класс `Game.Abilities.ShieldThornsEffect`, файл `features/abilities/melee/ShieldThornsEffect.cs`. Как работает: [[Шипы на щите]]. Схема: [[Схема способностей]].

Наследник [[WeaponAbilityEffect]]. Подключён — подписан на «при блоке» (`RunCombatEvents.Blocked`). Если в руках оружие ближнего боя и атакующий известен и жив, наносит ему `поглощено × ReturnFraction` прямо в здоровье (`Health.TakeDamage`, без брони и щита). Открытые числа: `ReturnFraction` (= доля × взятия), `TotalReturned` (всего возвращено за заход).
