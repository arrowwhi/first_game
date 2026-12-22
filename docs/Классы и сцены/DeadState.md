---
tags: [класс]
---

# DeadState

Смерть. `Game.Enemies.DeadState : EnemyState` ([[EnemyState]]), `[GlobalClass]`, файл `features/enemies/state_machine/DeadState.cs`. Узел `StateMachine/Dead` в `enemy.tscn`, на него ссылается `_deadState` машины.

- Вход: клип смерти (`Enemy.DeathAnimation`) с начала.
- Переходов нет, кадры мёртвого машина не зовёт. `RequiresTarget` и `CanBeInterruptedByHit` — `false`.
- Остальное о смерти делает [[Enemy]]: флаги физики, выход из группы, сигнал `Died`, удаление узла после клипа. Поэтому наследник `DeadState` (взрыв босса) меняет только то, что видно, а сигнал и удаление остаются общими.

Связи: [[EnemyStateMachine]], [[Поведение врага]].
