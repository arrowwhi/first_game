---
tags: [класс]
---

# ChaseState

Погоня. `Game.Enemies.ChaseState : EnemyState` ([[EnemyState]]), `[GlobalClass]`, файл `features/enemies/state_machine/ChaseState.cs`. Узел `StateMachine/Chase` в `enemy.tscn`.

- Вход: клип бега (`Enemy.MoveAnimation`).
- Кадр, по порядку:
  1. задано держание дистанции, у [[EnemyDef]] `PreferredRange > 0` и цель не дальше его — переход в держание: подошедшей вплотную цели стрелок сперва отходит;
  2. атака задана и `CanStart(расстояние до цели)` — переход в неё;
  3. иначе `Enemy.NavigateTo(позиция цели)`: бег по сетке с обходом соседей.
- `YieldsWhenStanding = true`: в кадре, где движение не задано (вход в погоню, переход в атаку не в счёт — там уже другое состояние), враг уступает дорогу соседям.

| Поле | В `enemy.tscn` | Смысл |
|---|---|---|
| `_attack` | `MeleeAttack` | атака из погони ([[EnemyAttackState]]); пусто — только бег |
| `_keepDistance` | пусто | держание дистанции ([[KeepDistanceState]]); у стрелка и мага — `KeepDistance` |

Связи: [[EnemyStateMachine]], [[Конечный автомат врага]], [[Поведение врага]].
