---
tags: [класс, сцена]
---

# HealFlash

Вспышка лечения: зелёный полупрозрачный усечённый конус (цилиндр без донышка, радиусы 1,1 и 0,6) вокруг героя, тает и удаляет себя. Класс `Game.Abilities.HealFlash : Node3D`, файл `features/abilities/active/HealFlash.cs`, сцена `features/abilities/active/heal_flash.tscn` (корень `HealFlash`, дочерний `Mesh`).

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_mesh` | `Mesh` | что тает (`Transparency` узла, общий материал не меняется) |
| `_time` | 0,6 с | сколько видна |

Только оформление. Создаёт [[HealEffect]] дочерним узлом героя, поэтому идёт вместе с ним. Отсчёт — в `_PhysicsProcess`.
