---
tags: [класс, сцена]
---

# RunSandbox

Тестовая сцена захода: арена, герой, камера и `run.tscn` без интерфейса. В игру не входит. Класс `Game.Run.RunSandbox` наследует `Node3D`.

- Скрипт: `features/run/RunSandbox.cs`
- Сцена: `features/run/run_sandbox.tscn`

Запуск:

```bash
godot-mono --path . features/run/run_sandbox.tscn
godot-mono --headless --path . --fixed-fps 60 --quit-after 600 features/run/run_sandbox.tscn   # без окна, 10 с
```

## Что на сцене

```
RunSandbox       Node3D, скрипт RunSandbox.cs
├─ Arena01       экземпляр arena_01.tscn
├─ Hero          экземпляр hero.tscn
├─ Enemies       Node3D, родитель врагов
├─ FollowCamera  экземпляр follow_camera.tscn, _target = Hero
└─ Run           экземпляр run.tscn: _hero = Hero, _enemiesRoot = Enemies, _spawnPoints = Arena01/SpawnPoints
```

Так же `run.tscn` вставлен в главную сцену: переопределением `[Export]` у экземпляра (см. [[Заход в главной сцене]]).

## Что делает скрипт

- В `_Ready` ставит героя в `HeroStart` арены, подписывается на сигналы [[RunController]] и [[WaveSpawner]] и вызывает `StartRun()`. Подписчики подключаются до старта: первые сигналы волны 1 приходят прямо внутри `StartRun`.
- Пишет в журнал (`GD.Print`) с временем от старта: начало волны, счётчик, показ маркера, появление врага, зачистку, перерыв, победу и поражение.
- На `AbilityChoiceRequested` в конце кадра берёт первый вариант (`ChooseAbility`), иначе песочница остановилась бы на выборе способности. В журнале строка «выбор способности (Active): берём fireball».
- В перерыве ждёт `_nextWaveDelay` секунд и сам вызывает `StartNextWave()`. Ожидание — `await ToSignal(...)` на таймере дерева: обработчик `async void` продолжается в другом кадре, как корутина C++20 с `co_await`. Таймер идёт по кадрам физики, поэтому с `--fixed-fps` журнал повторяется.

Пример начала журнала:

```
[  0,00] волна 1/10 началась, врагов 4
[  0,00] осталось 4/4
[  0,02] маркер в (-18, 0, -18)
[  1,00] маркер в (-6, 0, -18)
[  1,02] появился SkeletonMinion в (-18, 0, -18)
```

Герой управляется как обычно. Если не трогать его, скелеты убивают его примерно за 10 с и в журнале появляется поражение.

## Настройки (`[Export]`)

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_run` | `Run` | контроллер захода |
| `_spawner` | `Run/WaveSpawner` | спаунер, чьи сигналы пишутся в журнал |
| `_hero` | `Hero` | герой |
| `_heroStart` | `Arena01/HeroStart` | где встаёт герой |
| `_nextWaveDelay` | 2 с | пауза перед автоматическим `StartNextWave` |

## Связи

- Проверяет [[RunController]], [[WaveSpawner]], [[SpawnMarker]] и [[Ход захода]].
- Арена: [[Arena01]]. Герой: [[Hero]]. Камера: [[FollowCamera]].
