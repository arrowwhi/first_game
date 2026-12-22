---
tags: [класс, сцена]
---

# ChainLightningBolt

Видимая линия перескока [[Цепная молния|цепной молнии]]. Сцена `features/abilities/magic/chain_lightning_bolt.tscn`, корень `Node3D` со скриптом `Game.Abilities.ChainLightningBolt` и дочерним `MeshInstance3D` «Mesh» (цилиндр радиусом 0,06 м и высотой 1 м, светло-голубой, без освещения).

- `Setup(Vector3 from, Vector3 to)` — ставит узел в середину отрезка и строит базис: ось Y вдоль отрезка с масштабом на длину. `Length` — длина отрезка.
- `_PhysicsProcess` за `_lifetime` (0,3 с, `[Export]`) поднимает `Transparency` сетки до 1 и удаляет узел.

Создаёт [[ChainLightningEffect]] под `Context.ProjectileParent` (там же, где снаряды).
