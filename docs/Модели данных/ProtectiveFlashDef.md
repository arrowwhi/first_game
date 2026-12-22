---
tags: [модель, ресурс]
---

# ProtectiveFlashDef

«Защитная вспышка» — механическое усиление лечения (предел 1). Класс ресурса `Game.Abilities.ProtectiveFlashDef : AbilityDef`, файл `features/abilities/upgrades/ProtectiveFlashDef.cs`. Экземпляр `data/abilities/heal_protective_flash.tres`. Эффект на заход — [[ProtectiveFlashEffect]].

| Поле | Единицы | В `heal_protective_flash.tres` | Смысл |
|---|---|---|---|
| `InvulnerableTime` | с | 1,5 | неуязвимость героя после лечения |

Общие поля [[AbilityDef]]: `Kind` = 3, `Upgrades` — Id применяемой, `MaxTakes` = 1, `Weight` = 1. Числа черновые. Как работает: [[Усиления применяемых]], [[Лечение (способность)]].
