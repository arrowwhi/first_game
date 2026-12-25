---
tags: [класс, звук]
---

# RunSounds

Слушатель боя захода для звука (шаг 12): подписан на сигналы захода, героя, щита, добычи, способностей и событий боя и просит звук у [[ISoundSink]]. Класс `Game.Run.RunSounds : Node`, файл `features/run/RunSounds.cs`, своей сцены нет. Узел `RunSounds` — ребёнок корня `app/main.tscn` ([[Дерево главной сцены]]). Как устроен звук целиком — [[Звук]].

Ничего не решает и ничего не меняет: переводит событие в Id ([[SoundIds]]) и место. Автозагрузку [[Sound]] фича `run/` видеть не может (правило 6 зависимостей), поэтому получает её интерфейсом от [[Main]].

## Подключение

`Setup(RunController run, LootController loot, Hero hero, HeroLevel heroLevel, ISoundSink sink)` зовёт [[Main]] в `SetupSound`, до `StartRun`: первые сигналы волны 1 приходят внутри него. Повторный вызов отключает прежние модели. Подписки ставятся при входе в дерево и снимаются в `_ExitTree`; `HeroLevel` — объект Core профиля, он живёт в [[Session]] дольше захода, поэтому отписка обязательна.

При подключении посреди волны живые враги тоже получают подписку на рывок.

## Что во что

| Сигнал | Звук | Вид |
|---|---|---|
| `RunController.WaveStarted` | `wave_start` | интерфейс |
| `RunController.WaveCleared` (кроме последней волны; в бесконечном режиме — каждая, последней нет) | `wave_cleared` | интерфейс |
| `RunController.RunWon`, `RunLost` | `victory`, `defeat` | интерфейс |
| `RunAbilitiesController.AbilityTaken` | `ability_chosen` | интерфейс |
| `HeroLevel.LeveledUp` (событие C#) | `level_up` | интерфейс |
| `RunCombatEvents.WeaponHit` | крит — `hit_critical`; иначе по типу оружия `hit`, `arrow_hit`, `magic_hit` | мир, у цели |
| `RunCombatEvents.ShotFired` | лук — `bow_shot`, посох — `magic_cast` | мир, у снаряда |
| `RunCombatEvents.StrikePlaced` | `magic_cast` | мир, у героя |
| `RunCombatEvents.Blocked`, `Shield.BrokenChanged(true)` | `shield_block`, `shield_break` | мир, у героя |
| `RunCombatEvents.DodgeStarted` (шаг 13) | `dodge_roll` | мир, где начался перекат |
| `RunCombatEvents.BarrierRaised`, `BarrierAbsorbed` (только остаток больше 0), `BarrierBroken` | `barrier_raise`, `barrier_hit`, `barrier_break` | мир, у героя. Удар, разбивший барьер, звучит только разбитием: один звук на удар |
| зона урона героя `HitResolved` с `dealt > 0` | `hero_hurt` | мир |
| `Hero.Died`, `Hero.Revived` | `hero_death`, `hero_revive` | мир |
| `RunCombatEvents.EnemyKilled` | `enemy_death` | мир, у врага |
| `DashState.DashStarted` врага ([[DashState]]) | `enemy_dash` | мир, у врага |
| `RunAbilitiesController.ActiveUsed` | `ability_cast` | мир, у героя |
| `LootController.GoldChanged` (золото выросло) | `coin` | мир, у героя |
| `LootController.HealthPotionPicked`, `ManaPotionPicked` | `potion` | мир |
| `LootController.BuffStarted`, `ItemPicked` (значок в сигнале звук не использует) | `buff`, `item_pickup` | мир |

Урон, поглощённый щитом, звучит блоком, а не уроном героя. `GoldChanged` приходит и при подключении добычи (с нулём): монета звучит только когда сумма выросла.

Рывок: по `EnemySpawned` слушатель ищет среди состояний врага [[DashState]] и подключает `DashStarted` к своему методу через `Callable` (движок рвёт связь сам при удалении врага или слушателя).

## Связи

- Механизм: [[Звук]]. Куда просит: [[ISoundSink]] (реализация — [[Sound]]).
- Подключает: [[Main]]. Слушает: [[RunController]], [[RunCombatEvents]], [[Hero]], [[Shield]], [[LootController]], [[HeroLevel]], [[DashState]].
