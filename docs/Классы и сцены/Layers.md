---
tags: [класс]
---

# Layers

Битовые маски слоёв 3D-физики. Статический класс `Game.Shared.Layers`, файл `shared/Layers.cs`.

## Что в нём

| Константа | Слой в редакторе | Значение |
|---|---|---|
| `World` | 1 `world` | `1 << 0` |
| `Hero` | 2 `hero` | `1 << 1` |
| `Enemy` | 3 `enemy` | `1 << 2` |
| `HeroHurtbox` | 4 `hero_hurtbox` | `1 << 3` |
| `EnemyHurtbox` | 5 `enemy_hurtbox` | `1 << 4` |
| `Pickup` | 6 `pickup` | `1 << 5` |

Тип `uint`, как у `CollisionLayer` и `CollisionMask` в Godot. Слой номер N — это бит N−1. Маски складываются через `|`: `Layers.World | Layers.Enemy`.

Здесь `const`, а не `static readonly`, как в [[InputActions]]: `uint` — встроенный тип, для него `const` разрешён и подставляется при компиляции, как `constexpr` в C++.

## Связи

- Что значит каждый слой и кто на нём: [[Слои физики]].
- Имена слоёв в `project.godot` и эти константы нужно менять вместе.
