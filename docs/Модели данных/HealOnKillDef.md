---
tags: [модель, ресурс]
---

# HealOnKillDef

Числа пассивной способности «Лечение за убийство». Класс ресурса `Game.Abilities.HealOnKillDef : AbilityDef`, файл `features/abilities/passive/HealOnKillDef.cs`, `[GlobalClass]`. Экземпляр `data/abilities/heal_on_kill.tres`. Эффект на заход — [[HealOnKillEffect]].

| Поле | В `heal_on_kill.tres` | Смысл |
|---|---|---|
| `HealPerTake` | 5 | сколько здоровья возвращает одно убийство за одно взятие |

`Kind` = 1 (пассивная), `Weapon` = 0 (общая), `MaxTakes` = 3, `Weight` = 1. Одно убийство лечит на `HealPerTake × взятий`: 5, 10, 15. Не выше максимума здоровья и не мёртвого героя: это правило `HealthComponent.Heal`. Убийство — любая смерть врага захода, событие «при убийстве» ([[События боя захода]]). Числа черновые.

Своим классом, а не [[StatModifierAbilityDef]]: характеристики «лечение за убийство» нет, способность меняет механику через событие боя.
