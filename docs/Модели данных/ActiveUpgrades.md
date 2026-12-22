---
tags: [модель]
---

# ActiveUpgrades

«Мешок множителей» одной применяемой способности в заходе: доли взятых числовых усилений по параметрам. Класс `Game.Core.Abilities.ActiveUpgrades`, файл `core/Abilities/ActiveUpgrades.cs`, тесты `tests/Abilities/ActiveUpgradesTests.cs`.

| Член | Что делает |
|---|---|
| `Add(ActiveParam param, float percent, object source)` | добавить долю (0,15 — +15%, −0,1 — −10%) с источником. Неизвестный параметр, не конечная доля или `null`-источник — исключение |
| `int RemoveBySource(object source)` | снять все доли источника (сравнение по ссылке); вернуть, сколько снято |
| `float Sum(ActiveParam)` | сумма долей параметра |
| `float Factor(ActiveParam)` | `max(1 + сумма, MinFactor)` |
| `float Apply(ActiveParam, float baseValue)` | `baseValue × Factor` |
| `const float MinFactor = 0.2f` | нижний предел множителя: итог не меньше 20% базы |
| `int Count` | сколько записей |

Доли складываются, а не перемножаются — как проценты у [[Stat]]. Нижний предел — защита от нуля и отрицательных цены и перезарядки, а не баланс. Источник — эффект усиления ([[ActiveUpgradeEffect]]): одно взятие — одна запись, снятие усиления не трогает чужие.

Принадлежит эффекту применяемой: `ActiveAbilityEffect.Upgrades` ([[ActiveAbilityEffect]]). Перечисление параметров — [[ActiveParam]]. Как работает: [[Усиления применяемых]].
