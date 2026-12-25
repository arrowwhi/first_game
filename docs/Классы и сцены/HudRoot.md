---
tags: [класс, сцена, интерфейс]
---

# HudRoot

Интерфейс поверх игры: полоска здоровья героя, полоска прочности щита, полоска маны, строка слотов оружия, значки способностей Q/E, экран выбора способности, золото захода, значки усилений, сообщение о подборе, счётчик волны и врагов со ступенью сложности, стрелки на врагов за кадром, панель перерыва с кнопкой «дальше», подсказка управления в начале захода и панель исхода («Вы погибли», «Поражение», «Победа») с кнопками перезапуска и «В лагерь». Класс `Game.Hud.HudRoot` наследует `CanvasLayer`, файлы `features/hud/HudRoot.cs` и `features/hud/hud_root.tscn`.

По правилам интерфейса из `CLAUDE.md` (MVP) скрипт — это презентер, узлы `Control` — вид, а модели — [[HealthComponent]] и [[RunController]]. HUD модели только читает. Заход он меняет единственным вызовом `StartNextWave()` по кнопке «дальше»; сцену сам не перезагружает и не меняет, а просит об этом сигналами `RestartRequested` и `CampRequested`. Автозагрузки [[Session]] и [[SceneRouter]] HUD не читает: это делает корень сцены. Сам презентер класса героя не использует, кроме передачи героя строке слотов оружия ([[WeaponSlotsBar]]): ей нужен `Hero` (слоты и `WeaponsChanged`). Порядок фич это разрешает: `hud` правее `player`.

## Дерево узлов

```
HudRoot (CanvasLayer, process_mode = Always)
├─ %EnemyHealthBars (EnemyHealthBars)  весь экран, полоски над ранеными врагами; первым — под всем остальным HUD
├─ %HealthBar (ProgressBar)            левый верхний угол, отступ 20 px, 300 × 32 px
│  └─ %HealthLabel (Label)             «75 / 100» по центру полоски
├─ %ShieldBar (ShieldBar)              под полоской здоровья, 300 × 22 px, скрыта без щита
├─ %DodgeRollBar (DodgeRollBar)        на месте щита, 300 × 22 px, видна только с перекатом (шаг 13)
├─ %BarrierBar (BarrierBar)            на месте щита, 300 × 22 px, видна только с барьером (шаг 13)
├─ %ManaBar (ManaBar)                  под щитом (y 86–108), 300 × 22 px, скрыта без маны
├─ %ExtraLivesCounter (ExtraLivesCounter)  справа от полоски здоровья (328, 20), 80 × 32 px, скрыт без жизней
├─ %GoldCounter (GoldCounter)          правый верхний угол, 180 × 34 px, скрыт без добычи
├─ %BuffIcons (BuffIcons)              слева под полоской маны (20, 116), значки усилений
├─ %LootToast (LootToast)              вверху по центру под счётчиком волны, 400 × 40 px, скрыто
├─ %WeaponSlotsBar (WeaponSlotsBar)    левый нижний угол, отступ 20 px, 300 × 30 px, скрыта без героя
├─ %WaveCounter (VBoxContainer)        вверху по центру, скрыт без захода
│  ├─ WaveRow (HBoxContainer)          строка по центру (шаг 11)
│  │  ├─ %WaveLabel (Label)            шаблон «Волна {0} / {1}»
│  │  └─ %TierLabel (Label)            шаблон «Ступень {0}», золотистый, 20 pt
│  └─ %EnemiesLabel (Label)            шаблон «Осталось: {0} / {1}»
├─ %BossHealthBar (BossHealthBar)      внизу по центру над нижней строкой, 460 × 52 px, скрыта без босса
├─ %OffscreenArrows (OffscreenArrows)  весь экран, стрелки на врагов за кадром
├─ %IntermissionPanel (PanelContainer) внизу по центру, 380 px шириной, скрыта
│  └─ Content (VBoxContainer)
│     ├─ %IntermissionLabel (Label)    шаблон «Следующая волна: {0} из {1}»
│     └─ %NextWaveButton (Button)      «Дальше (Enter)»
├─ %AbilitySlotsBar (AbilitySlotsBar)  правый нижний угол, отступ 20 px, 316 × 64 px, скрыта без способностей
├─ %AbilityChoiceScreen (AbilityChoiceScreen)  весь экран, скрыт
├─ %ControlsTip (ControlsTip)          внизу слева над слотами оружия (левый край 72, низ 72 px от края холста),
│                                      ~291 × 80 px, скрыта; над затемнением выбора способности
├─ %OutcomePanel (Control)             весь экран, скрыта
│  ├─ Dim (ColorRect)                  затемнение, чёрный с прозрачностью 0,6
│  └─ Center (CenterContainer)
│     └─ Content (VBoxContainer)
│        ├─ %DeathTitle (Label)        «Вы погибли»
│        ├─ %DefeatTitle (Label)       «Поражение»
│        ├─ %VictoryTitle (Label)      «Победа»
│        ├─ %OutcomeWaveLabel (Label)  шаблон «Волна {0} из {1}»
│        ├─ %RestartButton (Button)    «Начать заново (Enter)»
│        └─ %CampButton (Button)       «В лагерь», скрыта, пока не включена SetCampAvailable
└─ %HitFeedback (HitFeedback, Node3D) шаг 12: цифры урона и вспышки в мире, process_mode = Pausable
```

Знак `%` — уникальное имя внутри сцены: скрипт находит узлы через `GetNode("%HealthBar")`, и узлы можно переставлять, не трогая код. Порядок детей — порядок рисования: стрелки лежат над полоской и счётчиком, но под панелями.

- `process_mode = Always`: HUD работает, даже если игру поставят на паузу.
- У полоски, счётчика и стрелок `mouse_filter = Ignore`, чтобы щелчки доходили до игры (атака мышью). Панель перерыва не на весь экран: вне её игра кликабельна, герой ходит и бьёт, дерево на паузу не ставится. Видимая панель исхода забирает себе щелчки и клавиши, которые идут через интерфейс и `_UnhandledInput`. Ввод, который читается опросом (`Input.GetVector` у героя), панели не глушат. Удар — нет: нажатие `attack` герой ловит в `_UnhandledInput`, поэтому щелчок по кнопке панели взмаха мечом не даёт ([[Удар мечом]]).
- Цвета и рамки заданы переопределениями стиля прямо в сцене. Общей темы пока нет: она появится в `shared/ui/` на шаге 10.
- Все тексты надписей лежат в `.tscn`. Надписи с числами хранят в `.tscn` шаблон с местами `{0}` и `{1}`: `_Ready` запоминает текст метки как шаблон, а код подставляет числа через `string.Format` (как `snprintf` по строке формата из ресурса). В редакторе такие метки показывают шаблон. Полоска HP пишет числа сама, формат «текущее / максимум»; округление обычное (99,0000153 → 99), но у живого героя текущее не меньше 1, чтобы при 0,4 HP не показывался ноль.

## Подключение моделей

Для каждой модели оба способа равноправны, можно и пересоединять.

| Модель | В редакторе | Из кода |
|---|---|---|
| здоровье | `[Export] _health` (так в [[HudTest]]) | `Setup(HealthComponent health)` (так [[Main]] и [[RunHudTest]]) |
| заход | `[Export] _run` | `SetupRun(RunController run)` (так [[Main]] и [[RunHudTest]]) |
| щит героя | `[Export] _shield` | `SetupShield(Shield shield)` (так [[Main]] и [[ShieldTest]]) |
| перекат героя | `[Export] _dodgeRoll` | `SetupDodgeRoll(DodgeRoll roll)` (так [[Main]] и [[MovesTest]]): передаёт его [[DodgeRollBar]] |
| барьер героя | `[Export] _barrier` | `SetupBarrier(Barrier barrier)` (так [[Main]] и [[MovesTest]]): передаёт его [[BarrierBar]] |
| слоты оружия героя | `[Export] _weaponsOwner` | `SetupWeapons(Hero hero)` (так [[Main]]) |
| запас жизней героя | тот же `_weaponsOwner` | тот же `SetupWeapons(Hero hero)`: передаёт героя и счётчику [[ExtraLivesCounter]] |
| мана героя | — | `SetupMana(ManaComponent mana)` (так [[Main]] и [[AbilityTest]]): передаёт её [[ManaBar]] |
| способности захода | — | `SetupAbilities(RunAbilitiesController abilities)` (так [[Main]] и [[AbilityTest]]): передаёт их [[AbilitySlotsBar]] |
| кнопка «В лагерь» | `[Export] _campAvailable` (по умолчанию `false`) | `SetCampAvailable(bool)` (так [[Main]]) |
| добыча захода | `[Export] _loot` | `SetupLoot(LootController loot)` (так [[Main]]) |
| уровень героя | — | `SetupProgress(HeroLevel heroLevel)` (так [[Main]]; объект Core из профиля) |
| поток комнат | — | `SetupRooms(RoomFlowController flow)` (шаг 14, так [[Main]] на бесконечном уровне): пока заготовка — поток только запоминается; затемнение, «Двери открыты» и стрелки к выходам добавит линия HUD фазы 3 |
| рекорд бесконечного режима | — | `SetupRecord(int best)` (шаг 14, так [[Main]]): рекорд профиля на начало захода, для панели исхода |
| отклик на попадание | тот же `_weaponsOwner` | тот же `SetupWeapons(Hero hero)`: передаёт героя в `HitFeedback.SetupHero`; враги — по `EnemySpawned` захода |
| приём героя для подсказки управления | тот же `_weaponsOwner` | тот же `SetupWeapons(Hero hero)`: передаёт героя в `ControlsTip.Setup` — строка ПКМ по `Hero.SecondaryMove` |

`Setup`, `SetupRun`, `SetupShield` и `SetupWeapons` можно вызывать до добавления HUD в дерево и после.

Строку слотов HUD так же только подключает: `SetupWeapons` передаёт героя в `WeaponSlotsBar.Setup`, а строка подписывается на `WeaponsChanged` сама. Щит HUD сам не слушает: `SetupShield` только передаёт его полоске [[ShieldBar]] (`ShieldBar.Setup`), а она подписывается, рисует и отписывается сама — маленькому элементу отдельный презентер не нужен (правило интерфейса 6 из `CLAUDE.md`). Без щита полоска скрыта, так в [[HudTest]] и [[RunHudTest]]. До `_Ready` модель только запоминается, а привязку делает `_Ready`: раньше узлы ещё не найдены. После `_Ready` привязка происходит сразу. Повторный `Setup` отписывает HUD от прежней модели.

Метод для захода назван `SetupRun`, а не второй перегрузкой `Setup`: Godot регистрирует для вызовов из GDScript и через `Call` только одну перегрузку с данным именем. Вызов `hud.Setup(run)` из GDScript уходил в `Setup(HealthComponent)` и падал с `InvalidCastException`.

Привязка уровня (шаг 9): HUD подписан на `HeroLevel.LeveledUp` (событие C#) и на каждый новый уровень зовёт `LootToast.ShowLevelUp(уровень, очки)`. Очки — разница с последним показанным уровнем × `PointsPerLevel`: одно большое начисление на два уровня даёт одно сообщение на каждый `LeveledUp` с правильной суммой. Отписка в `_ExitTree`: профиль живёт в автозагрузке дольше HUD. Сообщение уровня заменяет сообщение подбора в том же [[LootToast]] ([[Герой на профиле]]).

Привязка добычи (шаг 9): методы виджетов подписаны на сигналы [[LootController]] напрямую, без своих обработчиков: `GoldChanged` → `GoldCounter.ShowGold`, `ItemPicked` → `LootToast.ShowItem`, `BackpackFull` → `LootToast.ShowBackpackFull`, `BuffStarted` → `BuffIcons.ShowBuff`, `BuffEnded` → `BuffIcons.HideBuff`. Начальное золото HUD читает сам (`GoldCollected`): `Setup` добычи мог прислать `GoldChanged` до подключения. Секунды усилений HUD каждый кадр в `_Process` берёт у модели (`LootController.BuffTimeLeft(kind)` для каждого вида из `BuffIcons.ShownKinds`) и передаёт в `BuffIcons.SetTimeLeft`: своего отсчёта у виджета нет, поэтому на паузе дерева число стоит вместе с таймером модели. Ссылка `hud → items` разрешена порядком фич. Виджеты: [[GoldCounter]], [[LootToast]], [[BuffIcons]].

Привязка здоровья: подписка на `HealthChanged` и `Died`, затем показ `Current` и `MaxHealth`, а если компонент уже мёртв — то же, что по `Died`.

Привязка захода: подписка на `WaveStarted`, `EnemiesRemainingChanged`, `IntermissionStarted`, `AbilityChoicesFinished`, `RunWon`, `RunLost` и передача захода экрану выбора (`AbilityChoiceScreen.Setup(run)`, он слушает выборы сам), подпись ступени «Ступень N» по `run.Tier` (шаг 11; за заход ступень не меняется, сигнала нет), затем HUD рисует текущее состояние по свойствам `State`, `CurrentWave`, `TotalWaves`, `EnemiesRemaining`, `EnemiesTotal`. Поэтому подключение после `StartRun()`, в перерыве или после исхода даёт ту же картинку, что и сигналы. Лучше всего подключать до `StartRun()`: первые сигналы приходят прямо внутри него. `WaveCleared` HUD не слушает: за ним всегда приходит `IntermissionStarted` или `RunWon`.

Порядок при входе в дерево: сначала заход, потом здоровье, чтобы мёртвое здоровье при подключённом заходе не успело открыть «Вы погибли».

В `_ExitTree` HUD отписывается от всех моделей (здоровье, заход, добыча; они могут быть уже удалены: перед отпиской проверяется `IsInstanceValid`); если узел вернут в дерево, `_EnterTree` подпишет его снова и перерисует состояние. Фокус кнопке в этот момент дать нельзя (`_EnterTree` корня вызывается раньше, чем дети входят в дерево), поэтому `GrabFocus` тогда откладывается до конца кадра.

## Отклик на попадание (шаг 12)

Цифры урона, вспышки частиц и тряску камеры ведёт свой презентер [[HitFeedback]] (ребёнок `%HitFeedback`). HUD только передаёт ему героя (`SetupWeapons`) и каждого врага (`EnemySpawned`); подписки он держит и снимает сам. Свойство `HudRoot.HitFeedback` отдаёт его наружу — для переключателей `DamageNumbersEnabled` и `HitEffectsEnabled` (будущий экран настроек) и тестовой сцены [[HitFeedbackTest]]. Подробно — [[Отклик на попадание]].

## Полоски здоровья врагов

Виджет [[EnemyHealthBars]] (`%EnemyHealthBars`) рисует полоски над ранеными врагами сам: HUD только передаёт ему каждого врага по `EnemySpawned` (вместе с [[HitFeedback]]), а здоровье виджет опрашивает каждый кадр, подписок не держит. Босса виджет не берёт: у него [[BossHealthBar]]. Свойство `HudRoot.EnemyHealthBars` отдаёт виджет наружу: галочку «Полоски здоровья врагов» (`Enabled`) ставит [[Main]], проверки читают список и доли.

## Подсказка управления

Виджет [[ControlsTip]] (`%ControlsTip`) сам считает свои секунды и сам читает клавиши; HUD по сигналам захода говорит ему, когда показаться: `IntermissionStarted(1, …)` (выбор первой способности и перерыв перед волной 1) — `ShowBeforeFirstWave()`; `WaveStarted(1, …)` — `StartCountdown()`; перерыв перед волной 2 и дальше, `WaveStarted` волны 2 и дальше, `NotStarted` и панель исхода — `HideTip()`. Отсчёт волны 1 виджет запускает один раз за заход, поэтому повторное подключение того же захода (`ShowRunState` в волне 1) подсказку не возвращает; `BindRun` с другим заходом зовёт `ControlsTip.ResetForNewRun()`. Свойство `HudRoot.ControlsTip` отдаёт виджет наружу: галочку «Подсказки управления» (`Enabled`) и перечитывание клавиш (`RefreshKeys()`) после настроек из паузы ставит [[Main]]. Подробно — [[Подсказки новичку]].

## Что показывает

Как HUD реагирует на сигналы захода и в каком порядке — [[Интерфейс захода]]. Коротко:

| Событие модели | Что делает HUD |
|---|---|
| `HealthChanged(current, max)` | полоска и текст; при `current > 0` закрывает панель «Вы погибли» (на случай `Restore`). Поражение и победу не закрывает |
| `HealthComponent.Died()` | **заход идёт** (привязан, жив и не в `NotStarted`) — ничего, исход решает заход; **иначе** — панель исхода с «Вы погибли» |
| `WaveStarted(wave, total)` | прячет перерыв, показывает счётчик «Волна N / M» (в бесконечном режиме — «Комната N», шаблон `_roomFormat`) и строку врагов; подсказке управления — отсчёт на волне 1, скрыть с волны 2 |
| `EnemiesRemainingChanged(remaining, total)` | «Осталось: R / T» |
| `IntermissionStarted(nextWave, total)` | прячет строку врагов, показывает перерыв «Следующая волна: N из M», фокус на «Дальше»; если идёт выбор способности, перерыв скрыт. Подсказка управления видна перед волной 1, перед остальными скрыта |
| `AbilityChoicesFinished()` | то же, что `IntermissionStarted`: показывает перерыв с «Дальше» |
| `RunLost()` | панель исхода с «Поражение» и «Волна N из M» (волна гибели); в бесконечном режиме — «Пройдено комнат: N, рекорд: M» (шаблон `_roomsOutcomeFormat`; рекорд — наибольшее из `SetupRecord` и пройденных) |
| `RunWon()` | панель исхода с «Победа» и «Волна M из M» |
| `EnemySpawned(enemy)` захода | шаг 12: `HitFeedback.TrackEnemy(enemy)` — цифры и вспышки на этом враге ([[Отклик на попадание]]); `EnemyHealthBars.TrackEnemy(enemy)` — полоска над ним после первого урона ([[EnemyHealthBars]]); если `enemy.Def.IsBoss` — `BossHealthBar.Setup(enemy.Health, def.DisplayName)`: полоска босса появляется (шаг 7). При `SetupRun` посреди волны то же делается для уже живых `AliveEnemies` |

Бесконечный режим (шаг 14, `run.IsEndless`): подписи ступени нет (ступень меняется с глубиной), панель перерыва с «Дальше» не показывается, если волны начинает поток комнат (`run.WavesStartedByRoomFlow`): игрок идёт в открытую дверь ([[Переход между комнатами]]).

Стрелки: в `_Process`, пока `State == WaveInProgress`, HUD отдаёт виджету [[OffscreenArrows]] список `AliveEnemies` и текущую камеру (`GetViewport().GetCamera3D()`); в остальных состояниях и без захода стрелки убираются. Подробно — [[Стрелки на врагов за кадром]].

Правило «Вы погибли»: панель по смерти героя открывается, если захода нет, он уже удалён (`!IsInstanceValid`) или ещё в `NotStarted` — например, `StartRun()` не прошёл проверку данных и заход не начался. Иначе игрок остался бы без кнопки перезапуска. Если заход привязывают, когда герой уже мёртв, а заход не начат, HUD тоже показывает «Вы погибли».

Панель исхода одна на все исходы: виден ровно один заголовок, поэтому две панели сразу невозможны по построению. На исходе перерыв и стрелки прячутся, фокус получает «Начать заново»; «В лагерь» стоит под ней и видна при любом исходе. Строка `OutcomeWaveLabel` видна только у исхода захода.

Кнопки в фокусе сами нажимаются встроенным действием `ui_accept` (Enter, Space, Enter на цифровом блоке), поэтому своих действий ввода у HUD нет. Конфликта с управлением героя нет: герой использует WASD и ЛКМ, `ui_accept` и стрелки навигации фокуса (`ui_up` и др. на клавишах-стрелках) с ними не пересекаются.

## Кнопки

| Кнопка | Что делает |
|---|---|
| `NextWaveButton` | `RunController.StartNextWave()`. Двойное нажатие безопасно по контракту: вне перерыва метод ничего не делает. Панель прячет не кнопка, а сигнал `WaveStarted`. У кнопки метаданные `no_ui_sound` (шаг 12): нажатие звучит началом волны `wave_start`, без щелчка ([[Звук]]) |
| `RestartButton` | сигнал `RestartRequested()` |
| `CampButton` | сигнал `CampRequested()`. Видна, только если включена: `SetCampAvailable(true)` или `_campAvailable` в инспекторе |

## Сигналы

| Сигнал | Когда |
|---|---|
| `RestartRequested()` | игрок нажал «Начать заново» мышью или клавишей |
| `CampRequested()` | игрок нажал «В лагерь» (шаг 10) |

Слушает их корень игровой сцены и сам решает, что делать. `RestartRequested`: в главной сцене [[Main]], в тестовых [[HudTest]] и [[RunHudTest]]. `CampRequested` слушает только [[Main]] и переходит в лагерь через [[SceneRouter]] ([[Цикл игры]]). Поэтому кнопка «В лагерь» по умолчанию скрыта и её включает тот, кто слушает сигнал: `Main` зовёт `SetCampAvailable(true)` при сборке. В тестовых сценах ([[HudTest]], [[RunHudTest]] и других) кнопки нет.

## Как проверено

Скриптом без окна на [[RunHudTest]] и [[HudTest]] (подробности в этих заметках) и снимками из окна: счётчик со стрелками, перерыв, победа, поражение, «Вы погибли».

## Связи

- Модели — [[HealthComponent]], [[RunController]] (и босс через [[BossHealthBar]]), [[Shield]] (через [[ShieldBar]]), [[DodgeRoll]] и [[Barrier]] (через [[DodgeRollBar]] и [[BarrierBar]]), [[Hero]] (через [[WeaponSlotsBar]]), [[ManaComponent]] (через [[ManaBar]]), [[RunAbilitiesController]] (через [[AbilitySlotsBar]]), [[LootController]] (через [[GoldCounter]], [[LootToast]], [[BuffIcons]]), [[HeroLevel]] (через [[LootToast]]).
- Экран выбора способности — [[AbilityChoiceScreen]] с карточками [[AbilityCard]].
- Виджет стрелок — [[OffscreenArrows]].
- Полоски над ранеными врагами — [[EnemyHealthBars]].
- Подсказка управления — [[ControlsTip]], [[Подсказки новичку]].
- Тестовые сцены — [[HudTest]] (без захода), [[RunHudTest]] (с заходом).
- [[Интерфейс захода]], [[Стрелки на врагов за кадром]], [[Смерть и перезапуск]], [[Цикл игры]].
