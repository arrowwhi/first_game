---
tags: [класс]
---

# RoomFlowController

Поток комнат (шаг 14, фаза 2): ставит комнаты под узел `Stage`, открывает выходы после зачистки и выбора способности, по входу героя в открытую дверь меняет комнату и начинает следующую волну захода. Класс `Game.Run.RoomFlowController : Node`, файл `features/run/RoomFlowController.cs`, узел `RoomFlow` сцены `features/run/run.tscn` (дочерний у `Run`). Состоянием захода владеет [[RunController]]; поток решает только, когда и где начинается волна. На арене его не настраивают, и он ничего не делает. Как идёт смена — [[Переход между комнатами]].

## Открытый контракт

Сигналы, в порядке прихода за один переход:

| Сигнал | Когда |
|---|---|
| `ExitsOpened()` | выходы текущей комнаты открылись (после зачистки и выбора способности); `OpenExits` уже содержит их двери |
| `FadeRequested(bool toBlack, float seconds)` | просьба к интерфейсу затемнить (`true`) или снять затемнение (`false`). Пока всегда `seconds == 0`: в черноту — в кадре ухода, до `RoomLeaving`; из черноты — когда переход кончился, перед началом волны |
| `RoomLeaving(int exitSide)` | герой вошёл в выход `exitSide`, смена начинается: старая комната ещё стоит, `IsTransitioning == true`, ввод героя уже заблокирован |
| `RoomEntered(int depth, int entrySide)` | новая комната стоит, герой на точке входа; тот же кадр физики, что `RoomLeaving` |

Порядок за переход: `ExitsOpened` → (герой в двери) → `FadeRequested(true, 0)` → `RoomLeaving` → `RoomEntered` → (карта приняла сетку) → `FadeRequested(false, 0)` → `RunController.WaveStarted`.

| Член | Смысл |
|---|---|
| `bool Setup(RunController run, Hero hero, Node3D stage, RoomPoolDef pool, int seed)` | настраивает поток и ставит первую комнату (вход с юга): герой — на точку входа, заходу — точки появления и признак «волну начинает поток» (`RunController.SetupRoomFlow`). Звать до `StartRun`, после `SetupLevel` и `SetupEndless`. Нужны правила бесконечного режима у уровня (веса выходов). Зерно 0 — случайное. Ошибка данных — текст в журнал и `false` |
| `bool IsSetUp` | поток настроен |
| `int Depth` | номер текущей комнаты с 1; 0 — не настроен |
| `int RoomsCleared` | зачищено комнат за заход (номер последней пройденной волны) |
| `bool IsTransitioning` | идёт смена: от входа героя в дверь до начала волны новой комнаты |
| `Room? CurrentRoom` | текущая комната ([[Room]]) |
| `Array<Node3D> OpenExits` | двери открытых выходов (копия); пусто, пока выходы закрыты |

## Как работает

- Цепочку строит [[RoomPlanner]] из `pool.ToSpecs()` ([[RoomPoolDef]]) и `EndlessRulesDef.ExitCountWeights` со своим генератором (зерно `seed`). Вид комнаты — `Boss`, если `EndlessRules.IsBossRoom(depth)`, иначе `Combat`; пока комнаты босса в наборе нет, планировщик откатывается к боевой.
- Подписан на `WaveCleared` (счёт `RoomsCleared`), `IntermissionStarted` и `AbilityChoicesFinished` (когда выбор кончился или его не было) и `RunLost` захода. Перерыв перед волной 1 (выбор первой применяемой) — волна 1 начинается в этой же комнате в ближайшем кадре физики; перерыв после зачистки — открываются выходы.
- Вход в дверь (`Room.ExitEntered`) только запоминается; смена — в ближайшем `_PhysicsProcess` потока.
- Комната создаётся из `RoomDef.Scene`; набор держит сцены комнат загруженными на весь заход.
- После `RunLost` переходов нет: вход в дверь принимается только в перерыве.

## Кто подключает

[[Main]] у уровня с комнатами (`LevelDef.Rooms`): `SetupEndless`, затем `Setup`. На `RoomLeaving` `Main` подбирает лежащую добычу (`LootController.CollectRemaining`), на `RoomEntered` ставит камеру на героя без доезда (`FollowCamera.SnapToTarget`); HUD получает поток через `HudRoot.SetupRooms`.

## Как проверено

`checks/run/endless_rooms.gd` — три комнаты подряд на заглушке и смерть героя, см. [[Переход между комнатами]].

## Связи

- Заход: [[RunController]], [[WaveSpawner]]. Комнаты: [[Room]], [[RoomDoor]], [[RoomPoolDef]]. Правила: [[EndlessRulesDef]], [[Сложность по глубине]], [[Планировщик комнат]].
