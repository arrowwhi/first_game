---
tags: [класс, сцена, тест]
---

# PickupSandbox

Тестовая сцена добычи. Класс `Game.Items.PickupSandbox` наследует `Node3D`, файлы `features/items/pickups/PickupSandbox.cs` и `features/items/pickups/pickup_sandbox.tscn`. В игру не входит. Шаг 9.

Арена [[Arena01]], герой [[Hero]], камера [[FollowCamera]], узел `Pickups` и [[LootController]], без захода. HUD в песочнице нет: `hud` правее `items` в порядке фич (`CLAUDE.md`, правило 3 зависимостей), поэтому состояние добычи и героя пишется в надпись `Overlay/Info`: здоровье, `MoveSpeed`, `MeleePower`, `RangedPower`, золото захода, предметы, свободные места, сколько лежит, действующие усиления и последнее событие.

Запуск: `godot-mono --path . res://features/items/pickups/pickup_sandbox.tscn`.

## Клавиши

| Клавиша | Что делает |
|---|---|
| E | «убит» усиленный воин в 3 м перед героем: `DropFor("elite_warrior", …)`, предмет всегда |
| N | «убит» мелкий скелет там же: в основном одно золото |
| H | урон герою `_hurtAmount` (40): проверить зелье здоровья |
| R | новый заход добычи: здоровье полное, арена чистая, усиления сняты, добыча захода пуста |

`DropInFront(enemyId)` открыт для проверок скриптом.

## Настройки (`[Export]`)

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_seed` | 12345 | зерно добычи |
| `_tier` | 1 | ступень: уровень предметов |
| `_freeBackpackSlots` | 20 | вместимость рюкзака захода; 0 — проверить «Рюкзак полон» |
| `_hurtAmount` | 40 | урон по H |
| `_dropDistance` | 3 | на каком расстоянии перед героем «умирает» враг |
| `_itemDatabase`, `_lootMap` | `item_database.tres`, `loot_map.tres` | данные |

## Связи

- Проверяет: [[LootController]], [[Pickup]]. Механизмы: [[Добыча с монстров]], [[Временные усиления]].
- Сценарии в этой сцене (шаг 14): `checks/items/loot_tier_switch.gd`, `checks/items/collect_remaining.gd`, `checks/player/camera_snap.gd` ([[FollowCamera]]).
