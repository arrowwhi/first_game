---
tags: [класс]
---

# IdleState

Покой врага. `Game.Enemies.IdleState : EnemyState` ([[EnemyState]]), `[GlobalClass]`, файл `features/enemies/state_machine/IdleState.cs`. Узел `StateMachine/Idle` в `enemy.tscn`.

- Вход: клип стойки (`Enemy.IdleAnimation`).
- Кадр: стоит. Цель жива (`Enemy.HasLiveTarget`) и карта навигации прошла первую синхронизацию (`Enemy.IsNavigationReady`) — переход в `_next`.
- `RequiresTarget = false`: сюда машина уводит врага, когда цель умерла или удалена. Ожившая цель (`Restore`) снова выводит его в погоню.

| Поле | В `enemy.tscn` | Смысл |
|---|---|---|
| `_next` | `Chase` | куда при живой цели |

Связи: [[EnemyStateMachine]], [[Конечный автомат врага]].
