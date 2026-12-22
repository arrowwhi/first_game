---
tags: [модель, ресурс]
---

# HealDef

Числа лечения — применяемой способности. Класс ресурса `Game.Abilities.HealDef : AbilityDef`, файл `features/abilities/active/HealDef.cs`. Экземпляр `data/abilities/heal.tres`. Как работает: [[Лечение (способность)]]. Эффект на заход — [[HealEffect]].

| Поле | Единицы | В `heal.tres` | Смысл |
|---|---|---|---|
| `ManaCost` | мана | 25 | цена применения |
| `Cooldown` | с | 8 | перезарядка |
| `Amount` | здоровье | 35 | сколько возвращает одно применение |
| `FlashScene` | сцена | `active/heal_flash.tscn` | вспышка, корень [[HealFlash]]; можно не задавать |

Остальные поля — от [[AbilityDef]]: `Kind` = 2, `Weapon` = 0, `MaxTakes` = 1. Числа черновые.
