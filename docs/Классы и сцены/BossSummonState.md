---
tags: [класс]
---

# BossSummonState

Призыв мелких скелетов. `Game.Enemies.BossSummonState : EnemyState` ([[EnemyState]]), `[GlobalClass]`, файл `features/enemies/boss/BossSummonState.cs`. Узел `StateMachine/Summon` в сцене [[SkeletonBoss]]. Числа — из [[BossDef]] (группа «Призыв»).

## Фазы

| Фаза | Что происходит |
|---|---|
| `Windup` | `SummonWindup` (1,5 с): клип `Spellcast_Summon` (ускорен вдвое), босс стоит и доворачивается к цели, под ним растёт голубой круг от 0,2 до полного радиуса кольца `SummonRadius` |
| призыв | в конце подготовки: круг скрыт, `Enemy.RequestSummon(SummonScene, SummonCount, центр, SummonRadius)`; центр — позиция босса на полу (`Y = 0`) |
| `Recovery` | `SummonRecovery` (0,8 с): стойка, потом `_next` |

`Enemy.RequestSummon` шлёт сигнал `SummonRequested` ([[Enemy]]). Создаёт врагов не босс, а тот, кто создал босса: заход ([[WaveSpawner]], [[Призыв босса в заходе]]), [[BossTest]] или [[EnemySandbox]]. Лимит одновременно живых призванных держит тоже он: босс их не считает.

## Отсчёт

- Первый призыв — не раньше `SummonFirstDelay` (5 с) после появления босса (`OnSetup`).
- Следующий — через `SummonCooldown` (14 с) от начала подготовки, во второй фазе — `SummonCooldownEnraged` (8 с). Фаза определяется при входе в состояние ([[BossDef]] `IsEnraged`).
- Подготовка, оборванная смертью или пропажей цели, отсчёт тоже тратит.
- `CanStart(расстояние)` от расстояния не зависит: сцена и число заданы, отсчёт прошёл.

## Прерывания

`CanBeInterruptedByHit` по умолчанию, но у босса оглушения нет (`_hitStunState` пусто), поэтому попадание призыв не сбивает. Смерть или пропажа цели в подготовке — выход из состояния, круг скрыт, просьбы о призыве нет.

## Поля

| Поле | В `skeleton_boss.tscn` | Смысл |
|---|---|---|
| `_next` | `BossChase` | куда после паузы |
| `_telegraph` | `SummonTelegraph` | круг на полу: `Node3D` с `top_level`, сетка радиусом 1 м; пусто — без подсказки |
| `_windupAnimation`, `_windupAnimationSpeed` | `Spellcast_Summon`, 2 | клип подготовки |
| `_recoveryAnimation` | пусто | клип паузы; пусто — стойка врага |
| `_telegraphStartFraction`, `_telegraphHeight` | 0,2; 0,04 м | с какой доли радиуса растёт круг и на какой высоте лежит |

Для проверок: `Phase`, `IsReady`, `SummonsRequested`.

Связи: [[Приёмы босса]], [[Контракт врагов]] («Призыв»).
