---
tags: [модель, ресурс]
---

# PickupRulesDef

Числа подбора на арене. Класс ресурса `Game.Items.PickupRulesDef : Resource`, файл `features/items/PickupRulesDef.cs`, помечен `[GlobalClass]`. Экземпляр — `data/loot/pickup_rules.tres`, его читает [[LootController]] (поле `_rules` в `loot_controller.tscn`). Шаг 9.

## Поля

| Группа | Поле | В `pickup_rules.tres` | Смысл |
|---|---|---|---|
| — | `Id` | `pickup_rules` | имя файла |
| Монеты | `CoinAttractRadius` | 4 | с какого расстояния до героя (по горизонтали, м) монета летит к нему |
| | `CoinAttractSpeed` | 10 | скорость полёта монеты, м/с |
| | `MaxCoinsPerDrop` | 5 | сколько монет самое большее из одного врага; золото делится между ними ([[CoinSplit]]) |
| Зелья | `HealthPotionFraction` | 0,25 | доля максимума здоровья, которую лечит зелье (`DESIGN.md`, раздел 8) |
| | `ManaPotionFraction` | 0,25 | доля максимума маны; черновик |
| Лежащие объекты | `ScatterRadius` | 0,9 | радиус круга (м), по которому раскладываются объекты одного выпадения |
| | `Lifetime` | 0 | сколько секунд объект лежит до исчезновения; 0 — не исчезает (черновик) |

Проверка чисел — шаг «Карта добычи, подбор и усиления» в [[ItemDataCheck]].

## Связи

- Читает: [[LootController]], передаёт в [[Pickup]] (притяжение и время жизни). Механизм: [[Добыча с монстров]].
