---
tags: [класс]
---

# HitStunState

Оглушение после попадания. `Game.Enemies.HitStunState : EnemyState` ([[EnemyState]]), `[GlobalClass]`, файл `features/enemies/state_machine/HitStunState.cs`. Узел `StateMachine/HitStun` в `enemy.tscn`, на него ссылается `_hitStunState` машины.

- Вход (по `HandleHit` машины): направление отброса — от `Enemy.LastHitSource` по горизонтали; источник ровно в центре — назад относительно взгляда. Скорость — `EnemyDef.KnockbackSpeed`. Клип попадания с начала.
- Кадр: `Enemy.SetPlanarVelocity(отброс × (1 − время / HitStunDuration))` — скорость линейно спадает до нуля. Прошло `HitStunDuration` — в `_next`.
- `RequiresTarget = false`: оглушение доигрывается и без цели.

| Поле | В `enemy.tscn` | Смысл |
|---|---|---|
| `_next` | `Chase` | куда после оглушения; без цели машина сразу уведёт в покой |

Связи: [[EnemyStateMachine]], [[Поведение врага]].
