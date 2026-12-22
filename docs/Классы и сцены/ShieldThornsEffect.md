---
tags: [класс]
---

# ShieldThornsEffect

Эффект способности ([[ShieldThornsDef]]). Класс `Game.Abilities.ShieldThornsEffect`, файл `features/abilities/melee/ShieldThornsEffect.cs`. Как работает: [[Шипы на щите]]. Схема: [[Схема способностей]].

Наследник [[WeaponAbilityEffect]]. Подключён — подписан на «при блоке» (`RunCombatEvents.Blocked`). Если в руках оружие ближнего боя и атакующий известен и жив, наносит ему `поглощено × ReturnFraction` через его зону получения урона неблокируемым ударом от щита «без реакции» (`HurtboxComponent.TakeHitDetailed(..., unblockable: true, react: false)`, зону находит `WeaponAbilityEffect.HurtboxOf`): без брони и крита, отклик показывает цифру ([[Отклик на попадание]]), но `HitTaken` нет — враг не вспыхивает, не оглушается и продолжает атаковать. Открытые числа: `ReturnFraction` (= доля × взятия), `TotalReturned` (всего возвращено за заход).
