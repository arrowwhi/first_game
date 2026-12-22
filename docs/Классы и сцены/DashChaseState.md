---
tags: [класс]
---

# DashChaseState

Погоня с рывком: выбор «удар или рывок». `Game.Enemies.DashChaseState : ChaseState` ([[ChaseState]]), `[GlobalClass]`, файл `features/enemies/state_machine/DashChaseState.cs`. Узел `StateMachine/DashChase` в сцене [[EliteWarrior]].

Каждый кадр: если [[DashState]] говорит `CanStart(расстояние до цели)` — переход в рывок. Иначе — кадр обычной погони (`base.PhysicsUpdate`): бег к цели по сетке и обычный удар, когда цель ближе `AttackRange`.

`DashMinRange` больше `AttackRange`, поэтому вплотную враг бьёт, а между ними (у элиты 2,3–4 м) просто подходит. Порядок проверок неважен, пока это так.

Почему наследник, а не своё состояние с нуля: поля `_attack` и `_keepDistance` и логика погони остаются общими, а `ChaseState.PhysicsUpdate` уже виртуальный — общий код не правился.

| Поле | В `elite_warrior.tscn` | Смысл |
|---|---|---|
| `_dash` | `Dash` | рывок; пусто — обычная погоня |
| `_attack` (от [[ChaseState]]) | `MeleeAttack` | обычный удар |
| `_keepDistance` (от [[ChaseState]]) | пусто | держание дистанции не нужно |

Чтобы в эту погоню попадали, на неё перепривязаны `Idle._next`, `MeleeAttack._next`, `HitStun._next` и `Dash._next` ([[Конечный автомат врага]], раздел «Перепривязка переходов»).

Связи: [[Рывок врага]], [[EnemyStateMachine]].
