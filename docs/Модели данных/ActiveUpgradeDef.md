---
tags: [модель, ресурс]
---

# ActiveUpgradeDef

Числовое усиление применяемой способности. Класс ресурса `Game.Abilities.ActiveUpgradeDef : AbilityDef`, файл `features/abilities/upgrades/ActiveUpgradeDef.cs`. Одна схема на все числовые усиления: новое — только новый `.tres`, без кода (как [[StatModifierAbilityDef]] у пассивных). Эффект на заход — [[ActiveUpgradeEffect]].

| Поле | Тип | Смысл |
|---|---|---|
| `Param` | [[ActiveParam]] | какой параметр применяемой меняет; в `.tres` числом |
| `PercentPerTake` | `float` | доля за одно взятие: 0,15 — +15%, −0,1 — −10% |

`IsValid` — `Param` известное значение перечисления (`Enum.IsDefined`) и доля — конечное число. Иначе `DataError` (переопределение из [[AbilityDef]]) возвращает текст ошибки: его пишет в журнал [[RunAbilitiesController]] при загрузке набора, а [[ActiveUpgradeEffect]] не применяет такое усиление.

Общие поля [[AbilityDef]]: `Kind` = 3 (усиление), `Upgrades` = Id применяемой, `MaxTakes` = 3, `Weight` = 1. Итог параметра — база × (1 + сумма долей), не меньше 0,2 базы ([[ActiveUpgrades]]).

## Экземпляры

| Файл | `Upgrades` | `Param` | `PercentPerTake` |
|---|---|---|---|
| `fireball_damage.tres` | `fireball` | Power (1) | +0,15 |
| `fireball_area.tres` | `fireball` | Area (2) | +0,15 |
| `fireball_mana.tres` | `fireball` | ManaCost (4) | −0,15 |
| `whirlwind_damage.tres` | `whirlwind` | Power (1) | +0,15 |
| `whirlwind_area.tres` | `whirlwind` | Area (2) | +0,15 |
| `whirlwind_cooldown.tres` | `whirlwind` | Cooldown (3) | −0,1 |
| `heal_power.tres` | `heal` | Power (1) | +0,2 |
| `heal_mana.tres` | `heal` | ManaCost (4) | −0,15 |
| `heal_cooldown.tres` | `heal` | Cooldown (3) | −0,1 |
| `ice_wave_damage.tres` | `ice_wave` | Power (1) | +0,2 |
| `ice_wave_area.tres` | `ice_wave` | Area (2) | +0,15 |
| `ice_wave_duration.tres` | `ice_wave` | Duration (5) | +0,25 |

Параметр, который применяемая не читает (площадь у лечения), ничего не изменит: такие усиления в набор не кладутся. Как работает: [[Усиления применяемых]].
