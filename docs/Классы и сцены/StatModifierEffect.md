---
tags: [класс]
---

# StatModifierEffect

Эффект числовой пассивной способности ([[StatModifierAbilityDef]]). Класс `Game.Abilities.StatModifierEffect : AbilityEffect`, файл `features/abilities/passive/StatModifierEffect.cs`.

- **Подключение** (`OnAttached`): вешает на блок характеристик героя по одному модификатору `Modifier(Stat, ModifierKind, ValuePerTake, источник = эффект)` на каждое из `TimesTaken` взятий, одной пачкой (`StatBlock.Batch`: один пересчёт).
- **Взятие** (`OnTaken`), если эффект подключён: ещё один такой модификатор.
- **Отключение** (`OnDetached`): `RemoveBySource(this)` — снимает только свои модификаторы, если герой ещё не удалён.

Модификатор на каждое взятие, а не один с пересчётом значения: замена модификатора `MaxHealth` на миг уменьшила бы максимум и обрезала текущее здоровье ([[HealthComponent]], «Смена максимума во время игры»). Три взятия — три модификатора, четвёртое не даёт предел в [[RunAbilities]].

Кто читает характеристику — таблица в [[StatModifierAbilityDef]]. Схема: [[Схема способностей]].
