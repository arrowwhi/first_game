---
tags: [класс]
---

# EnemyStateMachine

Конечный автомат врага. Класс `Game.Enemies.EnemyStateMachine` наследует `Node`, помечен `[GlobalClass]` (есть в диалоге «Добавить узел»).

- Скрипт: `features/enemies/state_machine/EnemyStateMachine.cs`
- В сцене: узел `StateMachine` базовой сцены врага `enemy.tscn`, дети — состояния ([[EnemyState]]).

Как всё работает вместе: [[Конечный автомат врага]].

## Настройки (`[Export]`)

| Поле | В `enemy.tscn` | Смысл |
|---|---|---|
| `_initialState` | `Idle` | с чего враг начинает |
| `_idleState` | `Idle` | куда уходит враг без живой цели |
| `_hitStunState` | `HitStun` | оглушение после попадания; пусто — попадания не прерывают ничего |
| `_deadState` | `Dead` | смерть, из неё переходов нет |

Без `_initialState`, `_idleState` или `_deadState` `Setup` пишет ошибку и возвращает `false`, враг стоит.

## Открытые члены

- `Current` (`EnemyState?`) — текущее состояние; `null` до `Setup`. Для проверок и отладки: `Current.Name` — имя узла.
- `IsDead` — текущее состояние — смерть.
- `Setup(Enemy enemy)` — раздаёт ссылку на врага дочерним состояниям (`EnemyState.Setup`) и входит в `_initialState`. Зовёт [[Enemy]] в `_Ready`.
- `PhysicsUpdate(double delta)` — кадр: общий переход «нужна цель, а её нет → `_idleState`», иначе кадр текущего состояния и его переход. Зовёт `Enemy._PhysicsProcess` живого врага.
- `HandleHit()` — попадание: в `_hitStunState`, если оно задано и `CanBeInterruptedByHit` текущего истинно. Повторное попадание выходит из оглушения и входит в него заново.
- `HandleTargetLost()` — цель умерла: из состояния с `RequiresTarget` в `_idleState`.
- `HandleDeath()` — в `_deadState` из любого состояния.

Смена состояния: `ExitState()` старого, затем `EnterState()` нового. Сигналов у машины нет: наверх ей сообщать нечего, а снаружи текущее состояние читается через `Current`.

## Связи

- Владелец: [[Enemy]]. Состояния: [[IdleState]], [[ChaseState]], [[MeleeAttackState]], [[KeepDistanceState]], [[HitStunState]], [[DeadState]].
