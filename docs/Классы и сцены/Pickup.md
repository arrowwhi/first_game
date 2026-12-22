---
tags: [класс, сцена]
---

# Pickup

Подбираемый объект на арене: монета, зелье, усиление или предмет. Класс `Game.Items.Pickup` наследует `Area3D`, файлы `features/items/pickups/Pickup.cs` и `features/items/pickups/pickup.tscn`. Шаг 9.

Сам ничего не применяет и героя не знает: зона на слое 6 `pickup` с маской 2 `hero` (константы [[Layers]]) при входе тела героя шлёт наверх `Touched(Pickup pickup)`. Решает и применяет [[LootController]]: подобрал — удаляет объект, отказал — объект лежит дальше. Монета может лететь к цели: цель — любой `Node3D`.

## Вид

Перечисление `Game.Items.PickupKind` (файл `features/items/pickups/PickupKind.cs`), в сценах хранится числом:

| Значение | Число |
|---|---|
| `Coin` | 1 |
| `HealthPotion` | 2 |
| `ManaPotion` | 3 |
| `Buff` | 4 |
| `Item` | 5 |

## Сцены

Базовая `pickup.tscn`: корень `Pickup` (`Area3D`, `monitorable = false`), `CollisionShape3D` (сфера радиуса 0,8 на высоте 0,45: герой с капсулой 0,5 м подбирает предмет с 1,3 м между центрами), пустой `Visual` (модель, которая вращается и покачивается). Виды — наследуемые сцены:

| Сцена | Модель | Перекраска |
|---|---|---|
| `coin_pickup.tscn` | `kaykit_dungeon/coin` стоймя, ×1,4 | — |
| `health_potion_pickup.tscn` | `bottle_A_labeled_brown` ×0,9 + красное кольцо на полу | — |
| `mana_potion_pickup.tscn` | `bottle_A_green` ×0,9 + синее кольцо | — |
| `buff_pickup.tscn` | кристалл (`SphereMesh` с 4 гранями) + кольцо | по виду: оранжевый — двойной урон, голубой — скорость |
| `item_pickup.tscn` | `chest_gold` ×0,35 + луч и кольцо | по редкости: белый, зелёный, синий, фиолетовый; пятый вариант (4) — оранжевый у именного, `pickup_rarity_named.tres` ([[Именные предметы]]) |

Свои материалы — `assets/own/materials/pickup_*.tres` (прозрачные, без освещения). Импортированные модели не правились.

## Члены

| Член | Смысл |
|---|---|
| `Kind` | вид, задан в сцене |
| `Gold` | золото монеты (`SetGold`) |
| `Buff` | вид усиления (`SetBuff(kind, variant)`) |
| `Item` | предмет [[ItemInstance]] (`SetItem(item, variant)`); не Variant, сигналом не передаётся — сигнал несёт сам `Pickup` |
| `Variant` | какой материал из `_variantMaterials` надет на узлы `_tinted`; −1 — свой материал сцены |
| `Attract(target, radius, speed)` | ближе `radius` м (по горизонтали) летит к цели со скоростью `speed`; `null` — не летит |
| `SetLifetime(seconds)` | через сколько секунд исчезнуть; 0 — лежит всегда |
| `IsFlying` | летит ли сейчас к цели |
| `IsTouched` | касается ли сейчас тела героя: для повторной попытки без нового входа |
| `ItemBaseId`, `ItemRarity`, `ItemNamedId` | Id базы, число редкости и Id именного (пусто у обычного) — для проверок скриптом на GDScript |

Полёт и время жизни идут в `_PhysicsProcess`, вращение и покачивание модели — в `_Process` (только оформление).

## Связи

- Создаёт и слушает: [[LootController]]. Числа притяжения и время жизни: [[PickupRulesDef]]. Слои: [[Слои физики]].
- Механизм: [[Добыча с монстров]].
