---
tags: [класс, сцена]
---

# Main

Корень сцены захода (главной сцены до шага 10) и сборщик захода шага 3; с шага 9 — ещё и добычи захода и связки героя с профилем. Класс `Game.App.Main` наследует `Node3D`. С шага 10 игра стартует с главного меню, а сюда приходит из лагеря ([[Цикл игры]]); запуск сцены напрямую тоже работает.

- Скрипт: `app/Main.cs`
- Сцена: `app/main.tscn`

`Main` лежит в слое `app/` и поэтому может знать и героя, и заход, и HUD, и отладочную панель (правило зависимостей `app → features → shared → core` из `CLAUDE.md`). Сами фичи друг о друге не знают: враг получает цель как `Node3D` от [[WaveSpawner]], HUD получает компонент здоровья и [[RunController]].

## Что делает

В `_Ready` (дети к этому моменту уже готовы):

1. Ставит героя в точку старта арены: `_hero.GlobalPosition = _heroStart.GlobalPosition`, и даёт его оружию узел мира для снарядов: `_hero.ProjectileParent = _projectilesRoot` ([[Слоты оружия]]).
   Берёт профиль (`ResolveProfile`: `Session.Profile`, без автозагрузки — `HeroProfile.CreateNew` по `_defaultProfileRules`) и подключает героя к нему: `_profileBinder.Setup(_hero, profile, _itemDatabase)` ([[HeroProfileBinder]], [[Герой на профиле]]). До HUD и панели: связка меняет оружие и щит героя.
   Передаёт заходу ступень сложности (`SetupTier`, шаг 11, см. ниже). До HUD: он показывает номер ступени при подключении к заходу.
2. Подключает HUD к здоровью героя: `_hud.Setup(_hero.Health)`, к его щиту: `_hud.SetupShield(_hero.Shield)` (полоска прочности [[ShieldBar]]) и к слотам оружия: `_hud.SetupWeapons(_hero)` ([[WeaponSlotsBar]]).
3. Подключает HUD к заходу: `_hud.SetupRun(_run)` (вместе с ним — экран выбора способности [[AbilityChoiceScreen]]), к мане героя: `_hud.SetupMana(_hero.Mana)` ([[ManaBar]]) и к способностям захода: `_hud.SetupAbilities(_run.Abilities)` ([[AbilitySlotsBar]]), если они есть, и включает кнопку «В лагерь» на панели исхода: `_hud.SetCampAvailable(true)`.
   Подключает отладочную панель к характеристикам героя: `_debugPanel.Setup(_hero.Stats, _hero)`. Строка «Последний удар» панели слушает `Hero.DamageDealt` — удары любого оружия героя. Затем `_debugPanel.SetupProfile(profile, _itemDatabase)` (окно «Предметы профиля») и `_hud.SetupProgress(profile.HeroLevel)` (сообщение о новом уровне).
4. Подписывается на `HudRoot.RestartRequested`, `HudRoot.CampRequested`, `RunController.RunWon` (отметка пройденной ступени). На `RunLost` `Main` сам не подписан с шага 7: заморозки врагов больше нет, добычу по `RunLost` переносит подписка из `SetupLoot`.
5. Подключает добычу (`SetupLoot`, шаг 9), см. ниже.
6. Подключает паузу (`SetupPause`, шаг 12), см. ниже.
7. Запускает заход: `_run.StartRun()`. Последним, потому что первые сигналы приходят прямо внутри этого вызова: перерыв перед волной 1 с выбором применяемой способности ([[Выбор способности]]).

В `_ExitTree` отписывается от этих сигналов, переносит в профиль не перенесённую добычу захода, ставит `Session.ShopRestockDue = true` (заход сыгран: лагерь при входе обновит ассортимент магазина, [[CampScreen]]) и отписывает добычу и опыт от захода. Связка героя с профилем отписывается сама в своём `_ExitTree`.

Врагов `Main` больше не создаёт: их создаёт [[WaveSpawner]] захода по расписанию волн. Как соединены части: [[Заход в главной сцене]], как идёт сам бой: [[Бой героя со скелетами]].

### После поражения

С шага 7 `Main` врагов после поражения не трогает: каждый враг сам уходит в `Idle` по смерти своей цели и не бьёт по телу героя под панелью «Поражение». Раньше `Main` по `RunLost` выключал обработку узла `Enemies` (черновое решение шага 3); поле `_enemiesRoot` и обработчик убраны. Дерево на паузу не ставится. Подробно: [[Заход в главной сцене]], «После поражения».

### Перезапуск

По `RestartRequested` вызывается `GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene)`, один раз: флаг `_restartQueued` не даёт второму нажатию в том же кадре поставить вторую перезагрузку (она застала бы дерево без текущей сцены, и движок написал бы ошибку `current_scene is null`). Всё состояние захода живёт в сцене, а автозагрузка [[Session]] его не держит, поэтому новый заход — это перезагрузка сцены (`Won` и `Lost` у [[RunController]] конечные). Вызов отложен до конца кадра: сигнал приходит посреди обработки нажатия кнопки HUD, а перезагрузка вынимает сцену из дерева. Цепочка целиком: [[Смерть и перезапуск]].

### Добыча захода (шаг 9)

`SetupLoot` вызывает `LootController.Setup` ([[LootController]]): цель — герой, его `Health` и `Stats`, узел `Pickups`, база предметов и карта добычи, ступень захода `_run.Tier` (с шага 11; та же, что у врагов), зерно, свободные ячейки рюкзака профиля (`Capacity − Count`). Затем:

- `_hud.SetupLoot(_loot)` — HUD показывает золото, подбор и усиления ([[HudRoot]]);
- `_run.EnemyDied += _loot.DropFor` — смерть врага ведёт к броску и раскладке добычи (метод подписан на сигнал напрямую: сигнатуры совпадают);
- `_run.EnemyDied += AddExperience` — опыт за убийство (о призванных боссом `EnemyDied` не приходит: ни добычи, ни опыта, [[Призыв босса в заходе]]) сразу идёт в `profile.HeroLevel.AddExperience(tier.ScaleExperience(_loot.ExperienceFor(enemyId)))` (множитель опыта ступени, шаг 11): без накопления за заход, при поражении не теряется ([[Герой на профиле]]);
- `RunWon` и `RunLost` → `TransferLoot`;
- `_loot.ManaPotionPicked += _hero.Mana.RestoreFraction` (шаг 8) — зелье маны возвращает долю максимума маны героя ([[Мана]]). Отписка в `_ExitTree`.

`TransferLoot` забирает накопленное (`TakeRunLoot`, [[RunLoot]]) и кладёт золото в `Wallet` профиля, предметы в его `Backpack` (тот же профиль, что у связки: `Session.Profile` или профиль по умолчанию). Вызывается при победе, при поражении, перед перезапуском (`OnRestartRequested`, для добычи, подобранной после победы) и в `_ExitTree`. Повторный вызов переносит только новое, поэтому ничего не теряется и не удваивается. `Session.Save()` не вызывается: на диск сохраняет лагерь (`DESIGN.md`, раздел 10). Подробно: [[Добыча с монстров]].

Зерно добычи — `_lootSeed`; 0 — случайное при каждом запуске (`Random.Shared`, общий генератор .NET с зерном от времени, как `std::random_device`).

### В лагерь (шаг 10)

По `CampRequested` вызывается `SceneRouter.GoToCamp()` ([[SceneRouter]]): смена сцены на лагерь в конце кадра. Флаг `_restartQueued` общий с перезапуском, поэтому «Начать заново» и «В лагерь» в одном кадре дают одну смену сцены. Добыча захода переносится в профиль в `_ExitTree`, когда сцену вынимают из дерева, то есть раньше, чем лагерь при входе сохранит игру ([[CampScreen]]).

### Ступень сложности (шаг 11)

`SetupTier` берёт ступень из [[Session]] (`SelectedTier`; по правилу 6 зависимостей автозагрузку читает только корневой скрипт экрана), если выбранный в лагере уровень `SelectedLevelId` совпадает с уровнем захода `_run.Level.Id`. Без автозагрузки, без выбора уровня и при несовпадении (с предупреждением в журнале, как в «Победа и ступень») — ступень 1. Параметры ступени `Main` берёт из правил профиля (`_profile.Tiers.Rules.Tier(t)`, [[TierSpec]]) и зовёт `_run.SetupTier(t, EnemyHealthMultiplier, EnemyDamageMultiplier)` ([[RunController]]). Ступень вне правил (так быть не должно: `TrySelectRun` её не пропустит) — ошибка в журнале, заход идёт на ступени 1. `TierSpec` остаётся в поле: по нему `AddExperience` умножает опыт. Путь целиком: [[Ступени в заходе]].

### Пауза (шаг 12)

Весь код паузы — раздел «Пауза» в конце `Main.cs` (поле `_pauseMenu` и три метода; тип записан полным именем `Game.Menu.PauseMenu`, без строки `using`). `SetupPause`:

1. `GameSettings.EnsureLoaded()` — настройки игры, если сцену запустили напрямую и меню их не читало ([[GameSettings]]).
2. `_pauseMenu.Setup(CanPause, fromCamp)`: `fromCamp` — уровень выбран в [[Session]] (`SelectedLevelId` не пуст), тогда в паузе есть «В лагерь». `CanPause` не даёт открыть паузу на панели исхода (`Won`, `Lost`) и когда сцена уже уходит (`_restartQueued`, `SceneRouter.IsChanging`).
3. Подписка: `CampRequested` → `OnCampRequested` (тот же, что у кнопки панели исхода), `MainMenuRequested` → `OnMainMenuRequested` → `SceneRouter.GoToMainMenu()` с тем же флагом `_restartQueued`. Меню паузы — дочерний узел и живёт столько же, отписки нет.
4. `ApplyGameplaySettings`: галочки отклика на попадание из [[GameSettings]] — в `_hud.HitFeedback.DamageNumbersEnabled`, `HitEffectsEnabled` и `_camera.ShakeEnabled` (поле `_camera` — [[FollowCamera]]); повторяется по `PauseMenu.GameplaySettingsChanged` ([[Отклик на попадание]]).

Добыча переносится в `_ExitTree`, как при уходе в лагерь. Паузу дерева на выходе снимает само меню паузы и [[SceneRouter]]. Подробно: [[Пауза]], [[PauseMenu]].

### Победа и ступень (шаг 10)

По `RunWon` `Main` берёт [[Session]] (`GetNode<Session>(Session.AutoloadPath)`) и, если уровень захода выбран в лагере (`SelectedLevelId` не пуст), сверяет его с уровнем захода `_run.Level.Id`. Не совпадает — ступень не отмечается, в журнал идёт предупреждение (`GD.PushWarning`) с обоими Id. Совпадает — ступень отмечается пройденной: `Profile.Tiers.MarkCleared(SelectedLevelId, SelectedTier)` ([[DifficultyTiers]]). Прохождение высшей открытой ступени открывает следующую. На диск `Main` не пишет: сохранит лагерь при возврате. При прямом запуске сцены уровень не выбран, и отметки нет.

`Main` — корень экрана захода, поэтому по правилу 6 зависимостей может читать автозагрузки.

## Настройки (`[Export]`)

| Поле | В `main.tscn` | Смысл |
|---|---|---|
| `_hero` | `Hero` | герой ([[Hero]]) |
| `_hud` | `HudRoot` | HUD ([[HudRoot]]) |
| `_run` | `Run` | заход ([[RunController]]) |
| `_projectilesRoot` | `Projectiles` | куда оружие героя кладёт стрелы, снаряды и удары по площади |
| `_heroStart` | `Arena01/HeroStart` | где встаёт герой |
| `_debugPanel` | `DebugPanel` | отладочная панель ([[DebugPanel]]) |
| `_loot` | `LootController` | добыча захода ([[LootController]]) |
| `_pickupsRoot` | `Pickups` | куда кладутся объекты добычи ([[Pickup]]) |
| `_itemDatabase` | `data/items/item_database.tres` | базы и бонусы предметов ([[ItemDatabaseDef]]) |
| `_lootMap` | `data/loot/loot_map.tres` | какая таблица у какого врага ([[LootTableMapDef]]) |
| `_lootSeed` | 0 | зерно добычи; 0 — случайное |
| `_profileBinder` | `HeroProfileBinder` | связка героя с профилем ([[HeroProfileBinder]]) |
| `_pauseMenu` | `PauseMenu` | меню паузы ([[PauseMenu]]) |
| `_camera` | `FollowCamera` | камера захода: ей передаётся галочка «Тряска камеры» ([[FollowCamera]]) |
| `_defaultProfileRules` | `data/progression/profile_rules.tres` | правила профиля по умолчанию, когда автозагрузки [[Session]] нет ([[ProfileRulesDef]]) |

Путь `Arena01/HeroStart` ведёт вниз, во вложенную сцену арены. Его пишет редактор в `main.tscn`, в коде путей нет. Точки появления (`Arena01/SpawnPoints`) получает не `Main`, а заход: поле `_spawnPoints` у экземпляра `run.tscn`.

## Дочерние узлы

- [[Arena01]] — арена с навигационной сеткой, точками появления и `HeroStart`.
- [[Hero]].
- `Enemies` (`Node3D`) — сюда [[WaveSpawner]] добавляет врагов.
- `Projectiles` (`Node3D`) — сюда оружие героя кладёт снаряды и удары по площади: они не двигаются вместе с героем и переживают смену оружия.
- `Pickups` (`Node3D`) — сюда [[LootController]] кладёт монеты, зелья, усиления и предметы.
- [[FollowCamera]] с целью `_target = ../Hero`.
- `Run` — экземпляр `run.tscn` ([[RunController]] с дочерним [[WaveSpawner]]), поля в [[Заход в главной сцене]].
- [[HudRoot]].
- [[DebugPanel]] — отладочная панель характеристик (F3 или `` ` ``), над HUD, скрыта.
- [[LootController]] — экземпляр `features/items/loot_controller.tscn`, добыча захода.
- [[HeroProfileBinder]] — связка героя с профилем.
- [[PauseMenu]] — меню паузы (шаг 12), слой над HUD, скрыто.

Схема: [[Дерево главной сцены]].

## Что изменится

Перезапуск захода остался перезагрузкой сцены, а не переходом через [[SceneRouter]]: автозагрузку [[Session]] с профилем героя перезагрузка не затрагивает. `Main` читает из неё профиль и ступень, подключает к профилю героя, начисляет опыт, переносит добычу захода и отмечает пройденную ступень. После перезапуска сцены герой снова собирается из того же профиля. Множители выбранной ступени на врагов не действуют (план шага 11).
