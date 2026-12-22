---
tags: [модель, ресурс]
---

# FreezeDef

«Заморозка» — механическое усиление ледяной волны (предел 1). Класс ресурса `Game.Abilities.FreezeDef : AbilityDef`, файл `features/abilities/upgrades/FreezeDef.cs`. Экземпляр `data/abilities/ice_wave_freeze.tres`. Эффект на заход — [[FreezeEffect]].

| Поле | Единицы | В `ice_wave_freeze.tres` | Смысл |
|---|---|---|---|
| `FreezeTime` | с | 0,6 | сколько после волны враг стоит на месте |

Общие поля [[AbilityDef]]: `Kind` = 3, `Upgrades` — Id применяемой, `MaxTakes` = 1, `Weight` = 1. Числа черновые. Как работает: [[Усиления применяемых]], [[Ледяная волна]].
