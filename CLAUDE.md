# Игра: 3D-экшен с волнами монстров

Учебный пет-проект на **Godot 4.8 (.NET) + C#**. Что делаем — в [DESIGN.md](DESIGN.md), в каком порядке — в [PLAN.md](PLAN.md).

- С пользователем общаемся по-русски. Он программист с опытом C++, C# и Godot для него новые: приёмы C# стоит объяснять через сравнение с C++.
- Изменилось решение по дизайну — сразу обновить DESIGN.md.
- Изменилось правило архитектуры — сразу обновить этот файл.
- Закончена задача — обновить документацию в `docs/` (правила в разделе «Документация»).

## Команды

Запускаются из корня репозитория. Godot установлен как `godot-mono`, .NET лежит в `/usr/local/share/dotnet`.

```bash
dotnet build Game.csproj                      # собрать игру вместе с core/
dotnet test tests/Game.Core.Tests.csproj      # модульные тесты логики, движок не нужен
godot-mono --path . --editor                  # открыть редактор
godot-mono --path .                           # запустить игру: главное меню
godot-mono --path . res://app/main.tscn       # сразу заход, без меню и лагеря (на диск не пишет)
godot-mono --headless --path . --quit-after 20   # запустить без окна и выйти: проверка, что сцена стартует
godot-mono --headless --path . --import       # переимпортировать ресурсы после добавления файлов вне редактора
tools/export_macos.sh                         # собрать приложение для macOS (arm64) и zip для друга в build/
tools/export_macos.sh --check-only            # проверить уже собранное приложение: подпись, архитектура, .NET внутри
```

**Godot из терминала C# не собирает.** `godot-mono --path .` запускает последнюю собранную сборку из `.godot/mono/temp/bin/Debug/` (проверено с `--headless`, с путём к сцене и без него). `--import` и открытие редактора (`--editor`) её тоже не пересобирают. Поэтому после `git pull`, переключения ветки или правки `.cs` вне редактора сначала `dotnet build Game.csproj`, потом запуск. Признаки устаревшей сборки:

- `Cannot instantiate C# script because the associated class could not be found` у скрипта, класс которого в сборку ещё не попал;
- `NullReferenceException` в коде, которого в исходниках уже нет: номер строки в стеке указывает на текущий файл, а код там другой.

Проверено на шаге 0:

- `Game.csproj` и `core/` собираются под `net10.0`, тесты под `net11.0` (на машине стоит только рантайм 11, игра под ним запускается).
- Кнопка сборки в Godot собирает только `Game.csproj`, тесты она не трогает.
- Команда `dotnet sln add` без `--in-root` на этом решении падает с ошибкой о папке `core`; добавлять проекты нужно с `--in-root`.

Проверено на шаге 1:

- Персонажи KayKit смотрят в **+Z**, а в Godot «вперёд» — это −Z. Узел `Model` в сцене персонажа повёрнут на 180° вокруг Y, поэтому перед корня — обычная −Z: поворот через `Atan2(-x, -z)` или `LookAt` без `useModelFront`. Так же делать для скелетов.
- Зацикливание анимаций задаётся в `.import` модели: `_subresources` → `"animations"` → `"<имя>"` → `"settings/loop_mode": 1`. При импорте Godot дописывает к каждой упомянутой анимации ~2000 строк пустых слотов `slice_*`. Это его обычный формат: файл коммитится как есть, а сокращённая запись при свежем импорте снова развернётся и даст дифф.
- В `Knight.glb` все семь мешей оружия и щитов на `handslot_l`/`handslot_r` видимы по умолчанию. Лишние скрыты в `hero.tscn` переопределением `visible = false` при включённых Editable Children у `Model` (`[editable path="Model"]`).
- Рыцарь KayKit ростом около 2,3 м; капсула героя: радиус 0,5, высота 2,4.
- `Viewport.GetMousePosition()` читает системный курсор, в `--headless` он бесполезен. Прицел проверяется прямым вызовом `Hero.AimAtScreenPoint(...)`.
- Действия ввода, созданные скриптом через `ProjectSettings.save()`, получают `device = 16`; чтобы событие было «для всех устройств», как в редакторе, нужно явно ставить `device = -1`.

Проверено на шаге 2:

- Навигационная сетка арены запекается в редакторе (кнопка Bake NavigationMesh у `NavigationRegion3D`) или скриптом (шаг 7) и хранится в `arena_01.tscn` подресурсом `NavigationMesh`, в игре она заново не запекается. Вершины сетки лежат на 0,5 м над полом, поэтому расстояния до цели враг сравнивает по горизонтали.
- Карта навигации готова не сразу. Первые физические кадры `NavigationServer3D.MapGetIterationId` равен 0, а запрос к карте пишет ошибку «before first map synchronization». На первой итерации регион арены в карту ещё не попал и путь пуст, со второй путь есть. `NavigationAgent3D` сам перезапрашивает путь после изменения карты, поэтому врагу достаточно ждать итерации больше 0.
- В `Skeleton_Minion.glb` девять мешей тела прямо под `Skeleton3D`, мешей оружия нет: кости `handslot.l` и `handslot.r` есть, но на них ничего не висит. Высота модели около 2,2 м (2,17 м по мешам в позе покоя).
- Базис `Transform3D` в `.tscn` записан по строкам: первые три числа — x-компоненты осей X, Y, Z, а не вектор оси X. Поворот на +90° вокруг Y (ось X смотрит в −Z) записывается как `Transform3D(0, 0, 1, 0, 1, 0, -1, 0, 0, …)`, с точностью до `-4.37e-08` вместо нулей.
- Проверка без окна: `godot-mono --headless --path . --fixed-fps 60 -s /абсолютный/путь/check.gd`. Ключ `-s` принимает GDScript вне проекта, поэтому временные проверки не попадают в репозиторий. Из GDScript видны открытые методы и свойства узлов на C# (`hero.TryAttack()`, `hero.Health.Current`), сигналы C# подключаются по имени (`connect("Died", ...)`). Снимок из окна: тот же скрипт без `--headless`, `await RenderingServer.frame_post_draw`, затем `root.get_texture().get_image().save_png(...)`.

Проверено на шаге 3:

- Типизированный массив ресурсов (`[Export] Array<WaveDef>`) записывается в `.tres` как `Waves = Array[ExtResource("<id скрипта WaveDef>")]([ExtResource("..."), ...])`, вложенные подресурсы в нём — как `SubResource("...")`. Файлы, написанные так вручную, Godot грузит без ошибок. Сохраняя ресурс сам, Godot не пишет поля со значением по умолчанию и даёт `ext_resource` случайные `id`.
- Открытые свойства C# с типами, которые помещаются в `Variant` (`int`, `enum`, `Node`), читаются из GDScript (`rc.State`, `rc.CurrentWave`), хотя в `get_property_list()` их нет. Свойство типа `IReadOnlyList<Node3D>` (`RunController.AliveEnemies`) из GDScript даёт `null`: проверять его приходится из C#.
- `RunController.StartRun()` вызывается после подключения подписчиков: первые сигналы волны 1 приходят прямо внутри этого вызова.
- Проверка контракта без окна: дерево собирается в скрипте `-s` (`arena_01.tscn`, `hero.tscn`, узел `Enemies`, `RunController.cs` через `load(...).new()`), закрытые `[Export]`-поля присваиваются из GDScript по именам (`rc._level = ...`) до `add_child`. Враг убивается вызовом `enemy.get_node("HealthComponent").TakeDamage(1000.0)`.
- Перегрузки метода C# для GDScript и `Call` не различаются: Godot регистрирует только одну перегрузку с данным именем. Поэтому у подключения захода к HUD своё имя `SetupRun`, а не вторая перегрузка `Setup`.
- При повторном входе узла в дерево его `_EnterTree` вызывается раньше, чем в дерево входят дети. `GrabFocus` на дочернем `Control` в этот момент не сработает, его нужно отложить через `CallDeferred`.
- Чтобы в скрипте `-s` работала `ReloadCurrentScene()`, сцену нужно загружать через `change_scene_to_file`. Сцена, добавленная через `root.add_child(...)`, текущей не становится, и перезагрузка падает с ошибкой `Parameter "current_scene" is null`.
- `Input.parse_input_event` с `InputEventAction` `ui_accept` (нажатие, затем отпускание) нажимает кнопку в фокусе, и без окна тоже. Так проверяются «Дальше» и «Начать заново».
- `Camera3D.UnprojectPosition` для точки позади камеры отражает её через центр экрана. Перед проекцией нужна проверка `IsPositionBehind`.
- `ProcessMode = Disabled` у поддерева с `CollisionObject` внутри нельзя ставить из обработчика физики (сигналы `area_entered` и всё, что вызвано из них, например смерть от удара). Движок пишет `Disabling a CollisionObject node during a physics callback is not allowed` и зону, которая шлёт сигнал, из физики не убирает. Ставить только отложенно: `SetDeferred(Node.PropertyName.ProcessMode, (int)ProcessModeEnum.Disabled)`.
- Ошибки движка скрипт `-s` не видит и на код выхода они не влияют: после прогона лог нужно проверить `grep` на `ERROR`.
- Без окна корневое окно имеет размер 64 × 64, и HUD лежит за его краем: щелчок мышью по кнопке промахивается. Перед загрузкой сцены нужно `root.size = Vector2i(1152, 648)`, но не в `_initialize()` скрипта `-s`: оттуда движок потом сбрасывает размер обратно в 64 × 64. Работает первый кадр `_process` или метод, вызванный из `_initialize()` через `call_deferred`; `change_scene_to_file` вызывается там же, после размера. Проверять, что кнопка внутри окна (`get_visible_rect().encloses(...)`) и что пришёл её `pressed`, иначе проверка «щелчок не дал взмаха» пройдёт впустую.

Проверено на шаге 4:

- Без окна `Input.parse_input_event(InputEventMouseButton)` обновляет и `Input.is_action_pressed`, и позицию мыши (`get_mouse_position()`). `Viewport.push_input` с тем же событием не меняет ни то, ни другое.
- Без окна прицел героя тоже поворачивает его к позиции мыши, и для проверок удара это мешает. Поворот выключается так: `hero.set("_aimDeadZone", 100000)`.
- `SceneTree.physics_frame` срабатывает до `_physics_process` узлов того же кадра: на первом сигнале счётчик кадров узла ещё 0, поэтому счёт кадров в скрипте сдвинут на 1.
- В GDScript параметр `info := ""` получает тип `String` по значению по умолчанию: вызов с `int` падает с ошибкой «Cannot convert argument 1 from int to String».
- Умолчания `mouse_filter`: у `PanelContainer` и `Button` — `Stop`, у контейнеров вроде `VBoxContainer` — `Pass`, у `Label` — `Ignore`. Щелчок по подписи внутри панели доходит до фона `PanelContainer` и там останавливается, до `_UnhandledInput` героя не доходит. Скрытый `Control` щелчков не ловит.
- `_Input` первыми получают узлы, стоящие в дереве позже. `SetInputAsHandled()` в `_Input` останавливает событие для всех остальных узлов.
- `String.num(10.0, 2)` в GDScript даёт «10.0», а `ToString("0.##")` в C# — «10». При сравнении текста надписей в проверке хвост «.0» нужно отрезать.
- Классы Core (`StatBlock`, `Modifier`) из GDScript недоступны. Если проверке нужен модификатор, его вешает временный узел на C# под `res://`; до коммита узел удаляется, после удаления нужен `dotnet build`.
- Клавиши действий в `project.godot` заданы через `physical_keycode` (F3 = 4194334, `` ` `` = 96), несколько событий одного действия идут в `"events"` через запятую.
- На Mac F3 по умолчанию забирает система (Mission Control), поэтому у `toggle_debug_panel` второе событие — `` ` ``. Это та же физическая клавиша, что «ё»: при фокусе на `LineEdit` или `TextEdit` панель её не перехватывает.

Проверено на шаге 5:

- Ресурс `*Def` со ссылкой `PackedScene` на сцену нельзя назначать полем в самой этой сцене: получается цикл `sword.tres` → `melee_weapon.tscn` → `sword.tres`, и загрузка падает с «Parse Error: Busy». `_def` задаёт тот, кто ставит сцену (у меча — экземпляр в `hero.tscn`).
- Подписка `+=` на `[Signal]` C# хранится в источнике и при удалении подписчика не снимается: если источник живёт дольше, его сигнал вызывает удалённый объект (`ObjectDisposedException`). Когда источник может пережить подписчика (снаряд и его оружие), связь делается через `Connect(SignalName.X, Callable.From(метод))`: её движок рвёт сам при удалении подписчика.
- `PhysicsRayQueryParameters3D` с `CollideWithAreas = true` находит зоны (`HurtboxComponent`), `HitFromInside = true` работает и для тел, и для зон: луч, начатый внутри формы, её не пропускает.
- У `arrow.gltf` из KayKit остриё смотрит в −Y; чтобы стрела летела остриём в −Z, модель повёрнута на +90° вокруг X.
- Таймер `float`, который убывает или растёт шагами `delta` при 60 кадрах/с, из-за округления не попадает точно в границу: цикл 1/1,2 с длился 51 кадр вместо 50. Оружие сравнивает время с допуском 1e-4 с (`RangedWeapon.TimeEpsilon`, `MagicWeapon.CooldownEpsilon`).
- Наследованная сцена может заменить скрипт корня наследником класса (`homing_projectile.tscn` ставит `HomingProjectile` вместо `Projectile`); закрытые `[Export]`-поля базового класса, заданные в базовой сцене, продолжают работать. Узел базовой сцены в наследованной удалить нельзя, только скрыть (`visible = false`).
- `[Export]`-ссылку у экземпляра сцены можно перенаправить на узел, добавленный в сцене-владельце: `node_paths=PackedStringArray("_weapon")` и `_weapon = NodePath("RangedWeapon")` у экземпляра героя. Так тестовая сцена даёт герою другое оружие без правки `hero.tscn`.
- `GeometryInstance3D.Transparency` своя у каждого узла: эффект можно гасить, не меняя общий материал.
- Клавиша действия `swap_weapon` — X (`physical_keycode` 88). Снаряды героя добавляются в узел `Projectiles` главной сцены, а не под героя.
- Клип атаки героя играет только верх тела: у OneShot `Attack` тот же фильтр костей, что у `Block`, ноги идут из бега.
- Чтобы у каждого экземпляра героя был свой клип атаки (он меняется по оружию), `resource_local_to_scene` нужен и корню `AnimationNodeBlendTree`, и узлу `AnimationNodeAnimation`. Длину клипа даёт `AnimationTree.GetAnimation(name).Length`.
- Метод с параметром `record struct` или `in` (`TryAttack(in WeaponAim)`) Godot для GDScript не регистрирует: проверкам нужна обёртка с `Vector3`.
- После свежего `dotnet build` в чистой копии нужен `--import`, иначе GDScript не видит глобальные классы C#.

Проверено на шаге 6:

- Новая зацикленная анимация в `.import` модели добавляется копией блока соседней анимации (со всеми `slice_*`) под новым именем, в алфавитном порядке ключей. После `--import` дифф состоит ровно из этого блока.
- Фильтр костей у `AnimationNodeBlend2` и `AnimationNodeOneShot` в `.tscn`: `filter_enabled = true` и `filters = ["Rig/Skeleton3D:chest", …]`, путь считается от `root_node` дерева анимаций. Неотфильтрованные кости берутся со входа 0.
- Без окна ПКМ или ЛКМ через `Input.parse_input_event` по `Button` или фону `PanelContainer` поглощается интерфейсом и до `_UnhandledInput` не доходит, хотя `Input.is_action_pressed` для действия становится `true`. Игровой ввод, который не должен срабатывать по щелчку в интерфейсе, читается в `_UnhandledInput`, а не опросом `Input`.
- В первых кадрах без окна прицел поворачивает героя к курсору в (0, 0). Проверкам с направлением после `hero.set("_aimDeadZone", 100000)` нужно вернуть `hero.rotation = Vector3.ZERO`.
- Свойство C# интерфейсного типа (`IHitGuard? Guard`) в инспектор не экспортируется, оно задаётся только из кода. Метод, возвращающий `record struct` (`TakeHitDetailed`), Godot для GDScript не регистрирует.

Проверено на шаге 7:

- Обход соседей (RVO) движок считает в нескольких потоках (`navigation/avoidance/thread_model/avoidance_use_multiple_threads`, по умолчанию включено), поэтому толпа врагов встаёт с разбросом в сантиметры от прогона к прогону. Сценарии с толпой запускаются только с `--fixed-fps 60`, а пороги расстояний ставятся с запасом, не впритык к месту, где встаёт второй ряд.
- Переход состояния в наследуемой сцене врага меняется переопределением `[Export]`-ссылки базового узла: `[node name="Chase" parent="StateMachine" node_paths=PackedStringArray("_attack")]` и `_attack = NodePath("../RangedAttack")`. Узел базовой сцены при этом остаётся.
- В обработчике сигнала `Enemy.Died` текущее состояние автомата (`StateMachine.Current`) ещё прежнее: в `Dead` машина переходит после сигнала.
- Запуск игры в окне (не `--headless`) переимпортирует текстуры, которые движок впервые увидел в 3D: в их `.import` меняются `compress/mode` (0 → 2, сжатие для видеопамяти), `mipmaps/generate`, `detect_3d/compress_to` (1 → 0) и путь к файлу в `.godot/imported/`. Это обычное поведение Godot: такие `.import` коммитятся как есть. У новой модели тот же дифф появится после первого запуска её сцены в окне.
- У скелетов KayKit нет узлов `handslot_*`: оружие вешается через `BoneAttachment3D` на кость `handslot.r`. Арбалету в позе прицеливания нужен поворот +90° вокруг Y относительно кости.
- Луч линии огня нельзя пускать от кости руки: в беге и стойке она опускается до пола, а луч, начатый внутри пола, стен не видит. Луч пускается от фиксированной высоты над корнем врага.
- Запрос луча каждый кадр без освобождения иногда даёт сообщение об утечке физического мира при выходе. В `RangedAttackState` мир и ответ луча освобождаются через `using` (как локальный объект с деструктором в C++). Поэтому обёртку `World3D` нельзя хранить в поле: после чужого `using` она станет недействительной (`ObjectDisposedException`); мир берётся вызовом `GetWorld3D()` на месте.
- Сообщение при выходе `RID allocations of type 'GodotShape3D' were leaked at exit` (реже `ObjectDB instances were leaked`, `Leaked unsafe reference`, падение с `recursive_mutex lock failed`) — гонка завершения: сборка мусора .NET попала на разборку дерева, и поток финализаторов освободил ресурсы после остановки физического сервера. Появляется и пропадает от одного лишнего объекта в сцене. Лечится не в месте, которое «виновато», а принудительной сборкой в `Session` при выходе. Проверить гонку можно переменной окружения `DOTNET_GCgen0size=0x4000` (сборка идёт постоянно) или `0x20000000` (сборки нет).
- Новый враг добавляется и в карту добычи `data/loot/loot_map.tres`: иначе `ItemDataCheck` и `LootController` пишут предупреждение и берут таблицу по умолчанию.
- Тест, который удаляет героя, должен удалить и `FollowCamera`: камера держит ссылку на цель.
- Ошибка `InvalidOperationException: Handle is not initialized` в `ScriptManagerBridge.SwapGCHandleForType` — гонка движка. Ресурс со скриптом C# (`*Def`), на который не осталось ссылок, сборщик мусора уже забрал, а движок ещё не удалил, и в этот момент его снова берут из кеша ресурсов. Появляется, когда сцену много раз подряд загружают и освобождают (`load(...).instantiate()` в цикле сценария). Чтобы ресурсы не уходили и не возвращались, сцену держат загруженной: ссылку на `PackedScene` хранит тот, кто её создаёт повторно.
- Сборка шага: навигационную сетку можно перепечь скриптом без окна (`NavigationRegion3D.bake_navigation_mesh(false)` в `--headless`), результат совпадает с запеканием в редакторе. Тело врага с радиусом, равным радиусу агента сетки, всё равно цепляется за углы, поэтому сетка арены запечена под радиус 0,75 м — общий для всех врагов.
- Враги сами уходят в `Idle`, когда цель умерла, поэтому узел `Enemies` после поражения не замораживается.
- Скорость бега и броня врага — поля `EnemyDef` (`MoveSpeed`, `Armor`); правила характеристик у всех врагов общие (`data/stats/enemy_stat_rules.tres`).
- Призыв босса исполняет `WaveSpawner`: призванных помечает `IsSummoned`, одновременно живых не больше `LevelDef.MaxAliveSummoned`, волна ждёт заказанных (`PendingSummons`) и не заканчивается, пока они не появились и не убиты. `EnemyDied` о призванных не приходит (добычи и опыта нет), событие боя «при убийстве» приходит.
- Снимок из окна в сценарии надёжнее делать после `RenderingServer.force_draw()`. Бессмертие бота в сценариях должно переживать способности `max_health` и `extra_life`: здоровье восстанавливается каждый кадр, а не задаётся один раз.

Проверено на шаге 8:

- Заход начинается с перерыва: перед волной 1 идёт выбор применяемой способности (`RunController.State` равен `Intermission`, `CurrentWave` равен 0, `IsChoosingAbility`), и `StartNextWave()` заблокирован, пока выбор не сделан. Сценарий, которому нужна волна, сначала выбирает: `rc.ChooseAbility(rc.CurrentChoice[0].Id)` в цикле по `IsChoosingAbility`, затем `rc.StartNextWave()`. Враг, добавленный в перерыве, удаляется заходом с предупреждением.
- Из GDScript не видны свойства типа `IReadOnlyList<T>`: для проверок нужна копия-свойство типа `Godot.Collections.Array` (так сделан `RunController.CurrentChoice`).
- Зона атаки с уроном 0 удар не засчитывает: снаряд пролетает цель насквозь, `HitLanded` не приходит. Касание ловится подпиской на `AreaEntered` зоны (так сделан `FireballProjectile`).
- Дети проходят `_Ready` раньше родителя. Компоненту, которому нужен блок характеристик владельца, характеристики передаются через `Setup(...)` из `_Ready` владельца, а не через `[Export]` (так `ManaComponent` и `Shield`).
- Клавиши способностей: `ability_1` — Q, `ability_2` — E. Ввод читает `RunAbilitiesController`, а не герой.
- Перехват смертельного урона — `HealthComponent.DeathGuard` (`Func<bool>`, задаёт владелец из кода, как `HurtboxComponent.Guard`). Вернул `true` — удар не применяется, `Died` нет; так герой тратит дополнительную жизнь. Неуязвимость (`HealthComponent.InvulnerableFor`) живёт в здоровье: `TakeDamage` в это время ничего не делает, но зона получения урона по-прежнему шлёт `HitTaken`, а поднятый щит тратит прочность. `_PhysicsProcess` здоровья включён только пока идёт неуязвимость.
- Модификатор способности вешается отдельный на каждое взятие, а не один с пересчётом: замена модификатора `MaxHealth` (снять старый, повесить новый) на миг уменьшает максимум и обрезает текущее здоровье.
- Модификаторы способностей живут только на блоке героя и переживают пересчёт зеркала профиля (`HeroStatsMirror` снимает только свой источник): смена оружия, «надеть» из отладочной панели, новый уровень.
- Событие «при убийстве» (`RunCombatEvents.EnemyKilled`) поднимает `RunController` в той же обработке смерти врага, сразу после своего `EnemyDied` (по нему `Main` начисляет опыт и бросает добычу): источник один.
- Окно с `--fixed-fps 60` и снимками экрана добавляет кадры, которых сценарий не считает: длительность в кадрах сценарий меряет по `Engine.get_physics_frames()`, а не счётчиком своих `await`.
- Способность — это ресурс `XxxDef : AbilityDef` и объект эффекта на заход `XxxEffect : AbilityEffect` (обычный класс C#, не узел), который ресурс создаёт в `CreateEffect()`. Как добавить новую, описано в `docs/Механизмы/Схема способностей.md`.
- Внешний толчок врага (отбрасывание) делается дочерним узлом-статусом: в его `_PhysicsProcess` (идёт после кадра родителя) запомнить `Velocity` врага, поставить свою, вызвать `MoveAndSlide` и вернуть прежнюю. Автомат врага каждый кадр сам задаёт скорость, поэтому записать `Velocity` снаружи бесполезно; второй `MoveAndSlide` не проходит сквозь стены и не ломает состояния.
- Тип `RunCombatEvents` (обычный класс C#) из GDScript не виден: сценарии проверок получают его через временного помощника на C#.
- Новый вход у узла Godot получает новое имя, а не перегрузку (`TakeHitFrom`, `FilterHit`): GDScript и `Call` перегрузок не различают (см. шаг 3).
- Удар, который не должен оглушать цель (возврат урона шипами), идёт через зону получения урона с `react: false`: цифра урона над целью есть, реакции на удар нет.

Проверено на шаге 9:

- Стартовые характеристики героя имеют один источник — `data/progression/level_rules.tres`: `HeroDef` на него ссылается, своих чисел у него нет. Новый профиль создаётся только через `HeroProfile.CreateNew(rules, catalog)`: он сразу надевает стартовые предметы из `profile_rules.tres`. Тестовая сцена без `Session` создаёт профиль тем же путём.
- Прямой запуск `app/main.tscn` из проекта идёт на профиле автозагрузки `Session`: если есть `user://save.json`, герой берётся из него. Добыча и опыт такого захода остаются в памяти: сохраняет только лагерь.
- Опыт за врага задан в его таблице добычи (`LootTableDef.Experience`), а не в `EnemyDef`.

Проверено на шаге 10:

- Без окна перетаскивание мышью работает через `Input.parse_input_event`, если у движений с зажатой кнопкой задан `relative`: Godot копит его и начинает перетаскивание после 10 px. Идёт ли оно, показывает `Viewport.gui_is_dragging()`.
- Двойной щелчок скриптом — второе нажатие с `InputEventMouseButton.double_click = true`. Отпускание приходит в `_gui_input` того узла, где кнопку нажали, даже если курсор ушёл.
- В `PanelContainer` дочерний `Label` по умолчанию стоит по центру по вертикали; чтобы прижать его к краю, нужен `size_flags_vertical = 3` (Expand Fill).
- Данные перетаскивания (`_GetDragData`, `_CanDropData`, `_DropData`) идут как `Variant`; объект C# в нём должен наследовать `GodotObject` (`ItemDragData : RefCounted`). Пустой `Variant` из `_GetDragData` перетаскивание не начинает.
- Сценарию `-s` для чтения объектов Core (предмет в ячейке) нужен временный узел на C# под `res://`, как на шаге 4.
- `mouse_entered` приходит и во время перетаскивания. `NotificationDragBegin` и `NotificationDragEnd` получают все узлы: в начале данные даёт `Viewport.GuiGetDragData()`, в конце итог даёт `GuiIsDragSuccessful()`.
- `_DropData` приходит раньше, чем движок сбрасывает перетаскивание: внутри обработчика `GuiIsDragging()` ещё `true`. То, что нужно сделать после переноса, делается по `NotificationDragEnd`.
- В окне `GetGlobalMousePosition()` читает системный курсор, синтетическая мышь скрипта `-s` его не двигает. Ячейку под курсором экран берёт по наведению.
- Метод C# с параметром по умолчанию из GDScript с меньшим числом аргументов не вызывается: ошибка «Nonexistent function».
- Тестовая сцена экрана лагеря строит профиль в памяти (`HeroProfile` из `profile_rules.tres`), `Session` и `user://save.json` не трогает. Экран получает модель через `Setup(profile, …)` и сообщает о подтверждённых изменениях сигналом; сохраняет корневой скрипт лагеря.
- Смена сцены через `ChangeSceneToFile` при каждом переходе снова ловит гонку «Handle is not initialized» (`SwapGCHandleForType`, см. шаг 7): ресурсы `*Def` выгружаются и снова берутся из кеша. `SceneRouter` держит `PackedScene` экранов загруженными и переходит через `ChangeSceneToPacked`; 10 переходов «меню → лагерь → заход → лагерь → заход» подряд с `DOTNET_GCgen0size=0x4000` проходят чисто.
- Порядок `[autoload]` важен: корень удаляет детей с конца, первая автозагрузка удаляется последней. `Session` стоит первой, чтобы собрать мусор .NET после удаления сцен и других автозагрузок.
- Выбор способности, перерыв и панель исхода работают без `GetTree().Paused`. Пауза дерева есть только у меню паузы (шаг 12, действие `pause`, Esc).
- Сценарий `-s` переходит между экранами вызовами `SceneRouter` (`GoToCamp()` и т. п.) и ждёт 4 кадра: смена сцены отложена до конца кадра, новая сцена входит в дерево в конце того же кадра. Путь сохранения подменяется (`session.SavePath = ...` до первого экрана), так настоящий `user://save.json` не создаётся.
- `current_scene.name` в GDScript — `StringName`: массив имён сравнивается с массивом строк только после `String(...)`.
- Время записи файла для сравнения «файл не менялся» берётся через `System.IO.File.GetLastWriteTimeUtc` (точнее секунды); `FileAccess.get_modified_time` даёт секунды, и запись в ту же секунду неотличима.
- Провал отложения повреждённого файла воспроизводится папкой только для чтения (`chmod 555`): переименование внутри неё запрещено, а чтение работает.

Проверено на шаге 11:

- Множители ступени враг получает модификаторами на своём `StatBlock`, а не правкой `EnemyDef` (ресурс общий для всех врагов вида): `MaxHealth` Percent `h − 1`, `DamageBonus` Flat `d − 1`. Все атаки врагов (ближний удар, рывок, круг, стрела) читают `DamageBonus` через `AttackerStats` зоны атаки, поэтому одного модификатора хватает.
- Ступень доходит до врага по цепочке `Session.SelectedTier → Main.SetupTier → RunController.SetupTier → WaveSpawner.SetDifficulty → Enemy.SetDifficulty`. `Enemy.SetDifficulty` зовётся до `AddChild`, модификаторы вешаются в `_Ready` после `StatsComponent.Setup`: враг появляется с полным умноженным здоровьем. Призванные идут тем же путём спаунера.
- Ступень в сценарии `-s`: открыть её в профиле (`Profile.Tiers.MarkCleared` до нужной) через временный узел на C# под `res://` и выбрать `Session.TrySelectRun(level, tier)` до перехода в заход; путь сохранения подменён до первого экрана.
- Рывок элиты и босса в толпе волны почти не попадает: для проверки урона рывка нужна волна из одного врага (`WaveDef.new()` с одной группой).
- Перегрузка метода C#, у которой есть параметр не из типов Godot (например, запись Core `TierSpec`), скриптам GDScript не видна: генератор исходников Godot её пропускает, а перегрузка с типами Godot остаётся доступной из GDScript (`LootController.Setup` с 9 аргументами зовут скрипты, с `TierSpec` — только `Main`).

Проверено на шаге 12:

- Тряска камеры только в отрисовке: `RenderingServer.CameraSetTransform(GetCameraRid(), …)` в `_Process`. Узел камеры (и `GetCameraTransform()`) стоит на месте, поэтому `ProjectRayOrigin/Normal`, `UnprojectPosition` и прицел героя от тряски не зависят. Узел сам пишет своё положение в сервер при сдвиге в физическом кадре; обычный кадр идёт после физики и перекрывает его. `h_offset`/`v_offset` и дочерний узел для тряски не годятся: они входят в `GetCameraTransform()` и сдвигают луч прицела. Работает, пока интерполяция физики выключена.
- `CPUParticles3D` с `one_shot` шлёт `finished` и без окна. Связь `[connection signal="finished" from="." to="." method="queue_free"]` в самой сцене даёт одноразовую вспышку без кода (так сделаны сцены в `assets/own/vfx/`).
- Частицы `CPUParticles3D` (`local_coords = false`) вылетают при входе узла в дерево из того места, где он стоит в этот момент. Положение вспышки задаётся до `AddChild`, иначе первая порция частиц вылетает из начала координат.
- `Node3D` внутри `CanvasLayer` рисуется в 3D-мире окна, как обычно; его глобальное преобразование — локальное (родитель не `Node3D`). Так `HitFeedback` с надписями `Label3D` и частицами живёт внутри `hud_root.tscn`.
- `Label3D` с `billboard = 1` и `no_depth_test = true` читается поверх моделей; при камере на 14 м и угле обзора 50° `pixel_size = 0.01` и шрифт 40 дают около 20 px на экране 1152 × 648. Цвет меняется через `modulate`, прозрачность обводки — через `outline_modulate`.
- `QueueFree` удаляет узел только в конце кадра: предел «сверх него убрать самый старый» при многих событиях в одном кадре не держит число узлов (60 ударов за кадр давали около 100 вспышек). Держит его счёт вместе с ждущими удаления и пропуск новых сверх предела (`HitFeedback.SpawnEffect`).
- На паузе дерева `_Process` не идёт: `FollowCamera` по `NotificationPaused` возвращает картинку на место, сила тряски сохраняется и после паузы тряска продолжается.
- `Engine.TimeScale` для остановки кадра не подходит: он масштабирует время всей игры (перезарядки, перерыв, задержки, неуязвимость, анимации), а крит случаен, поэтому сценарии с `--fixed-fps 60`, считающие кадры, начинают зависеть от случая. Остановка кадра отложена.
- `GetTree().Paused = true` останавливает `_Process`, `_PhysicsProcess`, `_Input` и `_UnhandledInput` у узлов с `process_mode` `Inherit`/`Pausable`, сервер физики не шагает. `Engine.get_physics_frames()` при этом растёт. Узел с `Always` работает, его дети с `Inherit` тоже.
- `_Input` и `_UnhandledInput` идут с конца дерева: дети и узлы ниже по списку получают событие раньше. Поэтому подэкраны меню паузы стоят в сцене после её корня и закрываются по Esc первыми.
- Без окна (`--headless`) `DisplayServer.WindowGetMode()` возвращает 1 (`MINIMIZED`), а не `WINDOWED`; окно в таком запуске не трогать. Проверка: `DisplayServer.GetName() == "headless"`.
- На HiDPI-экране (Retina, масштаб 2) полный экран без растяжения рисует интерфейс в физических пикселях (окно 3456×2168), он втрое мельче, чем в окне. Поэтому в `project.godot` включено растяжение `display/window/stretch/mode = "canvas_items"`, `aspect = "expand"` при базовом 1152×648.
- При растяжении `canvas_items` у корневого вьюпорта два вида координат. Координаты холста (база 1152×648, на 4:3 при `expand` — 1152×864): `Viewport.GetMousePosition()`, `Camera3D.ProjectRayOrigin/Normal`, `UnprojectPosition`, `GetVisibleRect()`, прямоугольники `Control`. Координаты окна (физические пиксели): `DisplayServer.WindowGetSize()`, снимок `root.get_texture().get_image()`, позиция в событиях мыши для `Input.parse_input_event`. Перевод: `root.get_final_transform()` — из холста в окно (масштаб 1,667 при 1920×1080), его `affine_inverse()` — обратно. Прицел героя, стрелки за кадром и подсказки работают в координатах холста и от размера окна не зависят; `Hero.AimAtScreenPoint(...)` ждёт точку холста.
- Без окна растяжение не действует: сценарий `-s` с `root.size = Vector2i(1152, 648)` в `--headless` видит холст равным окну, как до растяжения. Размер окна в проверке с окном задаётся `DisplayServer.window_set_size(...)`, затем 2–3 кадра ожидания.
- Окно, которое перекрыто другими окнами или свёрнуто, macOS может не рисовать: `await RenderingServer.frame_post_draw` тогда ждёт бесконечно. В сценариях со снимками ждать отрисовку с пределом в кадрах.
- `ConfigFile.Load` на испорченном файле сам пишет `ERROR` движка («ConfigFile parse error»), даже если код обрабатывает код возврата. Отдельный неверный тип значения ошибок не даёт: `GetValue` возвращает `Variant` другого типа.
- `float` в `ConfigFile` пишется с полной точностью `double` (`0.800000011920929`), поэтому громкость округляется до трёх знаков перед записью.
- Исходные привязки действий из `project.godot` читаются как `ProjectSettings.GetSetting("input/<действие>")` — словарь с ключом `events`.
- Статический класс C# из GDScript не виден. Для проверок `-s` нужен временный узел на C# в `app/` (копия из папки проверки), который удаляется вместе с `.uid` после прогона.
- `SetValueNoSignal` у `Range` и `SetPressedNoSignal` у `BaseButton` заполняют виджеты без сигналов: открытие экрана не считается изменением.
- Сценарий `-s`, который шлёт события мыши, переводит точку из координат холста в координаты окна: `ev.position = root.get_final_transform() * cam.unproject_position(p)`. Без перевода при окне не 1152 × 648 (и при окне 64 × 64 по умолчанию, если размер не задан) прицел уходит в сторону: растяжение действует и без окна, как только размер корневого окна отличается от базового.
- Каталог `user://` для проверок изолируется подменой домашнего каталога: `HOME=<временная папка> godot-mono …`. Godot тогда кладёт данные в `<папка>/Library/Application Support/Godot/app_userdata/First Game/`, настоящие `save.json` и `settings.cfg` не читаются и не пишутся. `CFFIXED_USER_HOME` и `XDG_DATA_HOME` на macOS не действуют. `dotnet build` и `dotnet test` идут с настоящим `HOME`.

Проверено на шаге 12 (сборка приложения):

- Сборка для macOS: `tools/export_macos.sh`. Он сам делает `dotnet build`, `--import` и `godot-mono --headless --path . --export-release "macOS" "build/First Game/First Game.app"`, проверяет приложение и пакует zip. Сборку C# для приложения Godot делает во время экспорта (`dotnet publish -c ExportRelease -r osx-arm64 --self-contained`), результат лежит в `Contents/Resources/data_Game_macos_arm64/`.
- Первый экспорт качает с nuget.org `Microsoft.NETCore.App.Runtime.osx-arm64` (10.0.16, архив 37 МБ). Без `DisableTransitiveFrameworkReferenceDownloads=true` в `Game.csproj` и `core/Game.Core.csproj` SDK тянет ещё и `Microsoft.AspNetCore.App.Runtime.osx-arm64`.
- Для arm64 Godot требует `rendering/textures/vram_compression/import_etc2_astc=true`, иначе экспорт падает с ошибкой конфигурации. У текстур с VRAM-сжатием в `.import` после этого два формата.
- Пресет macOS: имени приложения в нём нет, оно берётся из `config/name`. `codesign/codesign=1` — встроенная подпись ad-hoc; права для .NET и hardened runtime Godot ставит сам.
- Собранному приложению нельзя передать сцену или `-s`: шаблоны экспорта собраны без подмены пути (для сцены ошибка «compiled without support for path overrides», `-s` молча не выполняется). Выпуск без окна проверяется только `--headless --quit-after N` от главной сцены.
- `OS.IsDebugBuild()` в редакторе и при `godot-mono --path .` даёт `true`, в `--export-release` — `false`. Отладочную панель в выпуске удаляет `Main`, её клавиши F3 и `` ` `` там свободны для переназначения. Ветку выпуска из исходников проверяют временной заменой условия на константу.
- `user://` собранного приложения тот же, что у игры из редактора, и `settings.cfg` у них общий: если в выпуске назначить F3 на игровое действие, игра из редактора при загрузке сбросит привязки на исходные (F3 там занята панелью).
- Проверка экспорта без записи в данные пользователя: `HOME=<временная папка>`, в ней ссылка `Library/Application Support/Godot/export_templates` на настоящую папку шаблонов (пустую папку с этим именем Godot создаёт сам при первом запуске — её сначала удалить) и `NUGET_PACKAGES=<настоящий HOME>/.nuget/packages`.
- `build/` лежит внутри `res://`: скрипт кладёт туда `.gdignore`, и пресет исключает `build/*`, иначе файлы прошлой сборки попадают в новую. В git папка не попадает.

## Архитектура

### Дерево проекта

Корень репозитория = `res://`. В квадратных скобках шаг PLAN.md, на котором папка появляется. Пустые папки заранее не создаём: папка появляется вместе с первым файлом.

```
game/
├─ project.godot  Game.csproj  Game.sln         [0] проект Godot, сборка Game (Godot.NET.Sdk)
├─ export_presets.cfg                           [12] пресет экспорта «macOS»
├─ default_bus_layout.tres                      [12] шины звука Master, Music, Sfx
├─ .editorconfig  .gitattributes  .gitignore    [0]
├─ CLAUDE.md  DESIGN.md  PLAN.md
├─ core/            [0] Game.Core.csproj: чистый C#, без Godot. В папке лежит .gdignore
│  ├─ Stats/        [4] Stat, Modifier, StatBlock, производные характеристики
│  ├─ Combat/       [4] формула урона, крит, броня
│  ├─ Abilities/    [8] AbilitySpec, AbilityPool, RunAbilities, AbilityOffer: две применяемые, усиления, пределы взятия; ActiveParam, ActiveUpgrades (мешок множителей числовых усилений применяемой)
│  ├─ Items/        [9] ItemBaseSpec, AffixSpec, AffixRoll, ItemInstance, ItemGenerator, Rarity, ItemSlot, EquipSlot, Equipment, Backpack, ItemTransfer, BuffKind, LootTableSpec, LootDrop, LootRoller, ItemProperty, ItemComparison, BuffSpec, BuffTimers, CoinSplit, RunLoot (добыча захода)
│  ├─ Progression/  [10–11] опыт, уровень, очки, цены предметов, магазин, ступени сложности; профиль героя HeroProfile, ProfileRules, стартовые предметы StartingItem; черновик раскладки очков AllocationDraft; HeroStatsMirror (характеристики и надетые предметы профиля → блок характеристик героя в заходе)
│  └─ Save/         [10] SaveData и JSON (System.Text.Json), поле version: SaveSerializer, SaveJsonContext, SaveMapper, IItemCatalog, ItemCatalog, SaveResult, SaveError, SaveWarning, SaveFileNames
├─ tests/           [0] Game.Core.Tests.csproj (xUnit), зеркалит папки core/. В папке лежит .gdignore
├─ docs/            [1] хранилище Obsidian: модели данных, их связи, механизмы архитектуры. В папке лежит .gdignore
├─ tools/           [12] export_macos.sh (сборка для macOS), macos_readme.txt и macos_licenses.txt (инструкция и лицензии для игрока). В папке лежит .gdignore
├─ app/             [0] main.tscn, Main.cs (корень захода); [10] автозагрузки Session (session.tscn, Session.cs, SessionLoadResult.cs) и SceneRouter (SceneRouter.cs, без сцены)
├─ shared/          [1] InputActions.cs; [2] Layers.cs, Groups.cs; [4] StatRulesDef.cs, DerivedStatRuleDef.cs, CombatRulesDef.cs; [6] IHitGuard.cs; [10] LevelRulesDef.cs, TierDef.cs, DifficultyRulesDef.cs, ProfileRulesDef.cs, PriceRulesDef.cs, ShopRulesDef.cs
│  ├─ components/   [2] HealthComponent, HitboxComponent, HurtboxComponent; [4] StatsComponent; [6] HitResult; [8] HitSource (откуда пришёл удар: место, характеристики атакующего, тип оружия)
│  └─ ui/           [10] ItemCell.cs + item_cell.tscn, ItemDragData.cs, ItemTooltip.cs + item_tooltip.tscn, StatRow.cs + stat_row.tscn, TitledPanel.cs + titled_panel.tscn, GoldLabel.cs + gold_label.tscn, IItemTextSource.cs, ItemTextFormat.cs, UiColors.cs, ui_theme.tres
├─ features/
│  ├─ player/       [1] hero.tscn, Hero.cs, движение, прицел, follow_camera; [2] melee_test.tscn, MeleeTestTarget.cs; [4] HeroDef.cs; [6] shield/ (Shield.cs, ShieldDef.cs); [8] ManaComponent.cs; [12] тряска камеры в FollowCamera (AddShake, ShakeEnabled)
│  ├─ arenas/       [2] arena_01.tscn (геометрия, навигация, точки появления), arena_01_test.tscn
│  ├─ weapons/      [5] WeaponDef.cs, Weapon.cs (общий класс оружия), WeaponAim.cs (прицел владельца), melee/ (MeleeWeapon.cs, MeleeWeaponDef.cs, melee_weapon.tscn), projectiles/ (Projectile.cs, ProjectileLaunch.cs, projectile.tscn), projectile_test.tscn, ProjectileTest.cs, ProjectileTestWeapon.cs, ranged/ (RangedWeapon.cs, RangedWeaponDef.cs, ranged_weapon.tscn), magic/ (MagicWeapon.cs, MagicWeaponDef.cs, MagicForm.cs, magic_weapon.tscn, HomingProjectile.cs, homing_projectile.tscn, AreaStrike.cs, AreaStrikeLaunch.cs, area_strike.tscn)
│  ├─ enemies/      [2] enemy.tscn, Enemy.cs, EnemyDef.cs, skeleton_minion/, enemy_sandbox.tscn, EnemySandbox.cs; [7] state_machine/ (EnemyStateMachine.cs, EnemyState.cs, EnemyAttackState.cs, IdleState.cs, ChaseState.cs, MeleeAttackState.cs, KeepDistanceState.cs, HitStunState.cs, DeadState.cs; общие для нескольких врагов: IDashDef.cs, DashChaseState.cs, DashState.cs, IAreaAttackDef.cs, AreaAttackState.cs), warrior/ (skeleton_warrior.tscn, warrior_sandbox.tscn), elite/ (elite_warrior.tscn, EliteWarriorDef.cs, elite_sandbox.tscn), mage/ (skeleton_mage.tscn, MageDef.cs, mage_area_strike.tscn), archer/ (skeleton_archer.tscn, ArcherDef.cs, RangedAttackState.cs, ArcherKeepDistanceState.cs, ArcherRepositionState.cs), boss/ (skeleton_boss.tscn, BossDef.cs, BossChaseState.cs, BossAreaAttackState.cs, BossSummonState.cs, boss_area_strike.tscn)
│  ├─ run/          [3] run.tscn, RunController.cs, RunState.cs, WaveSpawner.cs, spawn_marker.tscn, SpawnMarker.cs, WaveDef.cs, WaveGroupDef.cs, LevelDef.cs, run_sandbox.tscn, RunSandbox.cs; [8] AbilityChoiceKind.cs, моменты выбора применяемой в LevelDef.ActiveChoiceBeforeWaves
│  ├─ hud/          [2] hud_root.tscn, HudRoot.cs (полоска HP, панель смерти), hud_test.tscn, HudTest.cs; [3] счётчик, стрелки (OffscreenArrows.cs), перерыв, победа/поражение, run_hud_test.tscn, RunHudTest.cs; [5] строка слотов оружия (WeaponSlotsBar.cs, weapon_slots_bar.tscn); [6] полоска щита (ShieldBar.cs, shield_bar.tscn); [9] счётчик золота (GoldCounter.cs, gold_counter.tscn), сообщение о добыче (LootToast.cs, loot_toast.tscn), значки усилений (BuffIcons.cs, buff_icons.tscn); [8] выбор способности, мана, счётчик дополнительных жизней (ExtraLivesCounter.cs, extra_lives_counter.tscn); [7] полоска здоровья босса (BossHealthBar.cs, boss_health_bar.tscn); [12] hit_feedback/ (HitFeedback.cs, hit_feedback.tscn — отклик на попадание: цифры урона, вспышки, тряска; DamageNumber.cs, damage_number.tscn)
│  ├─ dev_tools/    [4] debug_panel.tscn, DebugPanel.cs (панель характеристик, F3 или `), debug_panel_test.tscn; [5] ranged_weapon_test.tscn, RangedWeaponTest.cs, magic_weapon_test.tscn, MagicWeaponTest.cs; [6] test_turret.tscn, TestTurret.cs, shield_test.tscn, ShieldTest.cs; [9] отладочные команды; [7] mage_test.tscn, MageTest.cs, archer_test.tscn, ArcherTest.cs, boss_test.tscn, BossTest.cs; [8] ability_test.tscn, AbilityTest.cs; [10] ui_gallery_test.tscn, UiGalleryTest.cs (галерея общих виджетов), stats_screen_test.tscn, StatsScreenTest.cs, inventory_screen_test.tscn, InventoryScreenTest.cs, shop_screen_test.tscn, ShopScreenTest.cs; [12] hit_feedback_test.tscn, HitFeedbackTest.cs
│  ├─ abilities/    [8] AbilityDef.cs (CreateEffect, DataError), AbilityPoolDef.cs, AbilityEffect.cs, ActiveAbilityEffect.cs (цена и перезарядка с усилениями), WeaponAbilityEffect.cs (основа способностей оружия: «оружие её типа в руках», поиск врага по характеристикам), AbilityContext.cs (с поиском эффекта по Id), RunAbilitiesController.cs (эффекты взятых способностей, ввод Q/E, мана и перезарядка), RunCombatEvents.cs (события боя захода: при выстреле, при убийстве, при попадании оружием, снаряд выпущен, удар по площади поставлен, при блоке), HeroCombatRelay.cs (пересылка сигналов оружия и щита героя в события боя; им владеет RunController)
│  │  ├─ active/    [8] FireballDef.cs, FireballEffect.cs, FireballProjectile.cs + fireball_projectile.tscn; WhirlwindDef.cs, WhirlwindEffect.cs + whirlwind_strike.tscn; HealDef.cs, HealEffect.cs, HealFlash.cs + heal_flash.tscn; IceWaveDef.cs, IceWaveEffect.cs + ice_wave_strike.tscn; SlowStatus.cs (замедление врага на время)
│  │  ├─ passive/   [8] StatModifierAbilityDef.cs + StatModifierEffect.cs (числовые пассивные), HealOnKillDef.cs + HealOnKillEffect.cs
│  │  ├─ melee/     [8] WideSwingDef/Effect, KnockbackDef/Effect + KnockbackStatus.cs (отброс врага узлом-статусом), ShieldThornsDef/Effect
│  │  ├─ ranged/    [8] SplitArrowDef/Effect, PierceDef/Effect, RicochetDef/Effect
│  │  ├─ magic/     [8] MagicAreaDef/Effect, ChainLightningDef/Effect, ChainLightningBolt.cs + chain_lightning_bolt.tscn
│  │  └─ upgrades/  [8] UpgradeEffect.cs (общая часть усиления применяемой), ActiveUpgradeDef.cs + ActiveUpgradeEffect.cs (числовые), BurningGroundDef/Effect, DoubleSpinDef/Effect, ProtectiveFlashDef/Effect, FreezeDef/Effect (меняющие механику)
│  ├─ items/        [9] ItemBaseDef.cs, AffixDef.cs, ItemDatabaseDef.cs (список баз и наборы бонусов), LootTableDef.cs, item_data_check.tscn, ItemDataCheck.cs, LootTableMapDef.cs, LootTableEntryDef.cs (карта «враг → таблица добычи»), BuffDef.cs, BuffEffectDef.cs, PickupRulesDef.cs, LootController.cs + loot_controller.tscn (бросок добычи, эффекты подбора), pickups/ (Pickup.cs, PickupKind.cs, pickup.tscn и сцены монеты, зелий, усиления, предмета, pickup_sandbox.tscn, PickupSandbox.cs); [10] ItemDatabaseTexts.cs (названия баз и бонусов для виджетов); [9] HeroProfileBinder.cs (связывает профиль с героем захода: характеристики, оружие и щит из экипировки); [11] NamedItemDef.cs, NamedAffixDef.cs (именной предмет и его бонус с заданным значением)
│  ├─ camp/         [10] camp_screen.tscn + CampScreen.cs (лагерь: вкладки, ступень, переходы, сохранение), inventory/ (inventory_screen.tscn, InventoryScreen.cs — экипировка и рюкзак), stats/ (stats_screen.tscn, StatsScreen.cs, primary_stat_row.tscn, PrimaryStatRow.cs — характеристики и уровень), shop/ (shop_screen.tscn, ShopScreen.cs — магазин)
│  └─ menu/         [10] main_menu.tscn, MainMenu.cs (стартовая сцена); [12] pause/ (pause_menu.tscn, PauseMenu.cs), settings/ (GameSettings.cs, settings_screen.tscn, SettingsScreen.cs, binding_row.tscn, BindingRow.cs, controls_hint.tscn, ControlsHint.cs)
├─ data/            только .tres, экземпляры классов *Def
│  ├─ enemies/                          [2] skeleton_minion.tres; [7] skeleton_warrior.tres, elite_warrior.tres, skeleton_mage.tres, skeleton_archer.tres, skeleton_boss.tres
│  ├─ heroes/                           [4] hero.tres
│  ├─ stats/                            [4] hero_stat_rules.tres, enemy_stat_rules.tres, combat_rules.tres
│  ├─ levels/level_01/                  [3] level_01.tres + wave_01…wave_10.tres
│  ├─ weapons/                          [5] sword.tres, bow.tres, staff.tres, meteor_staff.tres
│  ├─ shields/                          [6] hero_shield.tres
│  ├─ abilities/                        [8] ability_pool.tres; применяемые fireball, whirlwind, heal, ice_wave; crit_chance, attack_speed, max_health, move_speed, armor, mana_regen, extra_life (StatModifierAbilityDef); split_arrow; heal_on_kill; числовые усиления <применяемая>_damage/_area/_mana/_cooldown/_power/_duration (ActiveUpgradeDef); fireball_burning_ground, whirlwind_double_spin, heal_protective_flash, ice_wave_freeze; способности оружия wide_swing, knockback, shield_thorns, pierce, ricochet, magic_area, chain_lightning
│  ├─ items/bases/  items/affixes/  loot/   [9] девять баз, четырнадцать бонусов (mana_regen — только у именных), items/item_database.tres, loot/common_enemy.tres, elite_enemy.tres, boss.tres, loot/loot_map.tres, loot/pickup_rules.tres, loot/buffs/ (double_damage.tres, speed.tres)
│  ├─ progression/  difficulty/         [10] progression/level_rules.tres, profile_rules.tres, price_rules.tres, shop_rules.tres, difficulty/difficulty_rules.tres
│  └─ items/named/                      [11] шесть именных: dawn_blade, north_wind_bow, ash_staff, deep_well_amulet, old_guard_shield, courier_boots (NamedItemDef, список — NamedItems в item_database.tres)
└─ assets/
   ├─ third_party/  [0] kaykit_adventurers/, kaykit_skeletons/, kaykit_dungeon/, CREDITS.md
   └─ own/          [2] materials/hit_flash.tres; [9] materials/pickup_*.tres; [12] materials/hit_spark.tres, vfx/ (hit_spark.tscn, crit_spark.tscn, block_spark.tscn); [2+] ui/; [12] ui/icon.png (иконка приложения)
```

### Слои и сборки

1. Три проекта C# в одном `Game.sln`: `Game.csproj` (узлы и ресурсы Godot), `core/Game.Core.csproj` (обычная библиотека на `Microsoft.NET.Sdk`, без пакетов Godot), `tests/Game.Core.Tests.csproj` (xUnit, ссылается только на Core).
2. В `core/` живёт всё, что считается без сцены: характеристики, урон, генерация предметов, правила выбора способностей, опыт, цены, модель сохранения. `using Godot` там не компилируется, это и есть проверка правила.
3. Godot компилирует все `*.cs` под корнем, поэтому в `Game.csproj` вложенные проекты исключены через `DefaultItemExcludes` (`core/**;tests/**`), а Core подключён через `ProjectReference`.
4. Граница данных: класс ресурса `XxxDef : Resource` (слой Godot) отдаёт в Core неизменяемую запись через `ToSpec()` (`WeaponDef → WeaponSpec`). Core не видит ресурсов, узлы не дублируют формулы.
5. Перечисления, общие для данных и логики (`WeaponType`, `Rarity`, `ItemSlot`, `EquipSlot`, `StatId`, `AbilityKind`, `BuffKind`), объявлены в Core с явными числами. В `.tres` они хранятся числом: значения не переставлять и не переиспользовать. В инспекторе такое поле можно показать списком с подсказкой `[Export(PropertyHint.Enum, "Нет:0,Strength:1,…")]` (так `DerivedStatRuleDef.Primary`).
6. Случайность в Core только через переданный `System.Random` с зерном, не через `GD.Randf()`. Числа характеристик имеют тип `float`.

### Правила зависимостей (проверяются по `using` и именам классов)

1. `core/` не ссылается ни на что, кроме стандартной библиотеки .NET.
2. Направление: `app → features → shared → core`. Обратных ссылок нет. `data/` и `assets/` кода не содержат. Исключение одно: корневые скрипты экранов `CampScreen` и `MainMenu` подключают `Game.App`, чтобы прочитать автозагрузки `Session` и `SceneRouter` (правило 6). Проверка: `grep -rl "using Game.App" features/ shared/` выдаёт только эти два файла.
3. Порядок фич: `weapons ← player, enemies ← abilities, items ← run ← hud, camp, menu, dev_tools`. Фича использует только то, что левее. `player` и `enemies` не упоминают классы друг друга, они общаются через компоненты из `shared/components/` и цель типа `Node3D`. Это касается и сцен: тестовая сцена, которой нужны герой или враги, лежит в самой правой из нужных фич или в `dev_tools/`, а не в `weapons/` (`ranged_weapon_test.tscn`, `magic_weapon_test.tscn`).
4. Интерфейс зависит от игры, игра от интерфейса нет: в `player/`, `enemies/`, `weapons/`, `abilities/`, `items/`, `run/` нет `using Game.Hud`, `Game.Camp`, `Game.Menu`.
5. По дереву сцены: вниз идут вызовы методов, вверх сигналы. В коде нет `GetParent()` и путей с `..`. Зависимости приходят через `[Export]`, `%UniqueName` или метод `Setup(...)` при создании. Запрет не касается `NodePath`, которые редактор сам пишет в `.tscn`: значение `[Export]`-поля (`_target = NodePath("../Hero")` у камеры в `main.tscn`) или свойство узла (`anim_player = NodePath("../Model/AnimationPlayer")` у `AnimationTree`). Исключение: состояние конечного автомата врага (`EnemyState`) вызывает методы своего `Enemy` (`NavigateTo`, `FaceTarget`, `PlayAnimation`). Ссылку на врага оно получает от машины через `Setup(enemy)`, родителя не ищет; машину и соседние состояния не вызывает, а следующее состояние возвращает из `PhysicsUpdate`.
6. Автозагрузки читают только корневые скрипты экранов: `Main` (корень захода), `CampScreen`, `MainMenu`. Экраны вкладок лагеря, HUD, `RunController`, компоненты, враги, оружие и способности к ним не обращаются: модель они получают через `Setup(...)`, о действиях сообщают сигналами.

### Имена

1. Папки и все файлы, кроме `.cs`, пишутся в snake_case: `skeleton_minion.tscn`, `iron_sword.tres`. Файл `.cs` называется по классу в PascalCase (`SkeletonMinion.cs`). Сцена и скрипт её корня лежат рядом и совпадают с точностью до регистра. Исключение: наследуемой сцене без своего поведения отдельный скрипт корня не нужен, она работает на скрипте базовой сцены (`skeleton_minion/skeleton_minion.tscn` наследует `enemy.tscn` и использует `Enemy.cs`).
2. Внутри `core/` и `tests/` действуют обычные правила .NET: папки в PascalCase, они же сегменты пространства имён.
3. Пространства имён: `Game.<Папка>` для слоя Godot (`Game.Player`, `Game.Enemies`, `Game.Shared`, `Game.App`), `Game.Core.<Папка>` для логики. Только file-scoped (`namespace Game.Enemies;`). Подпапки внутри фичи и внутри `shared/` своего сегмента в пространство имён не добавляют (`shared/components/` → `Game.Shared`).
4. Класс не называется так же, как последний сегмент любого пространства имён, иначе будет ошибка CS0118. Поэтому папка героя называется `player/` (класс `Hero`), корень HUD называется `HudRoot`, а классов `Run`, `Camp`, `Menu`, `App`, `Player` нет.
5. Суффиксы: `*Def` для класса ресурса, `*Spec` для его записи в Core, `*Component` для узла-компонента, `*Controller` для узла-оркестратора, `*Screen` для полноэкранного интерфейса.
6. Узлы в сцене пишутся в PascalCase. Корень называется как сцена (`SkeletonMinion`), компонент как его класс.
7. Между узлами используется `[Signal]` с делегатом `XxxEventHandler`, имя в прошедшем времени (`Died`, `HealthChanged`, `WaveCleared`). Подписка идёт через `+=`, строк нет. Если подписчик живёт меньше источника, отписываться в `_ExitTree`. В Core используются обычные `event Action<...>`.
8. Действия ввода в snake_case: `move_left`, `move_right`, `move_up`, `move_down`, `attack`, `block`, `swap_weapon`, `ability_1`, `ability_2`, `pause`, `toggle_debug_panel`. В коде только константы из `shared/InputActions.cs`.
9. Слои 3D-физики. Имена заданы в настройках проекта, константы лежат в `shared/Layers.cs`:

   | № | Имя | Кто на слое |
   |---|---|---|
   | 1 | world | пол, стены, колонны |
   | 2 | hero | тело героя |
   | 3 | enemy | тела врагов |
   | 4 | hero_hurtbox | зона получения урона героя |
   | 5 | enemy_hurtbox | зона получения урона врагов |
   | 6 | pickup | монеты, зелья, предметы |

   Слой отвечает на вопрос «кто я», маска на вопрос «кого ищу». Зоны атаки и снаряды слоя не имеют, только маску: у героя 5, у врагов 4, у снарядов дополнительно 1.
10. Приватные поля пишутся как `_camelCase`. Ссылки на узлы объявляются как `[Export] private HealthComponent _health = null!;`.
11. Масштаб: 1 единица равна 1 м, пол в плоскости XZ на высоте 0.

### Данные

1. Определение класса ресурса (`[GlobalClass] public partial class WeaponDef : Resource`) лежит в папке своей фичи. Класс ресурса, общий для нескольких фич, лежит в `shared/` (`StatRulesDef` нужен и герою, и врагам). Экземпляры `.tres` лежат в `data/<вид>/`.
2. Всё, что может поменяться при настройке баланса, хранится в `.tres`. В скриптах нет игровых чисел, кроме значений `[Export]` по умолчанию.
3. Загруженный ресурс общий для всех, кто его загрузил. Во время игры `*Def` только читается, изменяемое состояние живёт в объектах Core и в узлах.
4. У каждого `*Def` есть строковый `Id`, равный имени файла без расширения. После появления сохранений он не меняется: сохранение ссылается на `Id`, а не на путь `res://`. Исключение: вложенный подресурс без своего файла (например `WaveGroupDef` внутри `wave_01.tres` или `DerivedStatRuleDef` внутри `hero_stat_rules.tres`) своего `Id` не имеет.
5. Наборы (пул способностей, базы предметов, пулы бонусов по слотам) задаются явным ресурсом-списком, а не сканированием папки.
6. Переименование `[Export]`-свойства молча теряет значения в `.tres` и `.tscn`. Переименовывать нужно вместе с заменой по тексту этих файлов.
7. Экземпляры предметов (с выпавшими бонусами) и прогресс героя являются объектами Core и сохраняются в JSON, а не как ресурсы.

### Ассеты

1. Сторонние паки лежат в `assets/third_party/<pack>/`. Туда копируются только используемые файлы (glTF/GLB и текстуры) с исходными именами, плюс файл лицензии пака. Сырые архивы хранятся вне репозитория.
2. `assets/third_party/CREDITS.md` содержит пак, автора, ссылку, версию, дату и лицензию.
3. Всё идёт в обычный git без LFS, включая файлы `*.import` и `*.uid`. Папка `.godot/` игнорируется.
4. Импортированные модели не правятся. Сцена фичи включает модель дочерним узлом `Model`. Свои материалы и эффекты лежат в `assets/own/`.

### Автозагрузки

1. Их не больше трёх, они лежат в `app/` и не содержат игровой логики.
2. `Session` [10] — сцена `app/session.tscn`; правила профиля (`ProfileRulesDef`) и список предметов (`ItemDatabaseDef`) она получает через `[Export]`. Держит профиль (объект Core: герой, экипировка, рюкзак, золото, ассортимент магазина, ступени сложности), выбор захода (уровень и ступень), флаг «заход сыгран» для обновления магазина и генератор ассортимента (`System.Random` с зерном при запуске игры), читает и пишет `user://save.json`. Сериализация находится в `core/Save/`. Запись идёт через временный файл с заменой; повреждённый файл не затирается, а откладывается рядом; файл более новой версии игры не трогается, и запись запрещена до новой игры. Запуск игры и заход на диск ничего не пишут: пишет только лагерь (при входе и после каждого изменения профиля). При выходе `Session` удаляется последней и перед этим собирает мусор .NET (`FlushManagedGarbage`), пока серверы движка живы; поэтому в `[autoload]` она стоит первой.
3. `SceneRouter` [10] — скрипт `app/SceneRouter.cs` без сцены, в `[autoload]` после `Session`. Переключает экраны меню, лагеря и захода: сцены загружены один раз при запуске и держатся всё время игры, переход откладывается до конца кадра (`ChangeSceneToPacked`), второй запрос до его выполнения отбрасывается. Перезапуск захода идёт мимо него (перезагрузка текущей сцены). Перед сменой сцены снимает паузу дерева (`GetTree().Paused = false`): уход из захода через меню паузы. Третье место зарезервировано под звук.
4. Глобальной шины событий нет. События боя («при выстреле», «при убийстве», «при попадании оружием», «снаряд выпущен», «удар по площади поставлен», «при блоке») принадлежат объекту захода `RunCombatEvents`, который создаёт `RunController` и передаёт через `Setup()`. Поднимает их тоже только `RunController`: выстрел и смерть врага своими обработчиками, сигналы оружия и щита героя — через `HeroCombatRelay`. Контроллер способностей и эффекты событий не поднимают, только слушают.
5. Состоянием захода владеет `RunController` в `run.tscn`; `Session` держит только постоянный профиль. Профиль читает корневой скрипт `Main` и передаёт дальше через `Setup`: герой живёт на нём через `HeroProfileBinder`, опыт за убийства, добыча и отметка пройденной ступени пишутся в него сразу, в памяти. Модификаторы захода (усиления, способности, отладка) висят только на герое и в профиль не попадают. На диск профиль записывает лагерь при возврате, заход не пишет.
6. Настройки игры (громкость шин, окно, VSync, клавиши, галочки отклика на попадание) — не автозагрузка, а статический класс `GameSettings` в `features/menu/settings/` [12]. Всё, к чему они применяются, — глобальные серверы движка (`AudioServer`, `DisplayServer`, `InputMap`), жизненный цикл узла им не нужен. Класс читает `user://settings.cfg` (`ConfigFile`, отдельно от `save.json`) один раз за запуск: `GameSettings.EnsureLoaded()` зовут `MainMenu` и `Main` в `_Ready`. Пишет файл только экран настроек при закрытии или уходе из дерева открытым, если игрок что-то изменил; запуск игры и проверки файл не создают. Класс лежит в фиче `menu`, а не в `app/`: его зовут экраны `menu`, а фичи не подключают `Game.App` (правило 2 зависимостей не расширяется). Галочки «Цифры урона», «Вспышки попаданий», «Тряска камеры» класс только хранит: к HUD и камере их применяет корень захода `Main` — при входе и по сигналу `GameplaySettingsChanged` (`SettingsScreen` → `PauseMenu` → `Main`); статических событий у класса нет. Звук на шаге 12 ставит свои плееры на шины `Music` и `Sfx`, громкость уже на них.

### Интерфейс

1. У трёх зон кода три подхода. Объекты мира (герой, враги, снаряды) собираются из узлов и компонентов и на роли не делятся. Правила с числами живут в `core/`. Интерфейс (HUD, лагерь, меню) строится по MVP (Model–View–Presenter).
2. Роли в интерфейсе: модель — объекты Core и компоненты из `shared/components/`; вид — сцена экрана и её виджеты (узлы `Control`); презентер — скрипт корня экрана (`HudRoot`, `*Screen`).
3. Виджет только показывает и сообщает о действии игрока сигналом (`Clicked`, `Dropped`). Модель он не меняет и игровую логику не вызывает.
4. Все изменения модели идут через скрипт экрана: он получает сигнал виджета, вызывает метод модели, а по её событию (`event Action<...>` в Core, сигнал у компонента) обновляет виджеты.
5. Виджет может принять объект Core для показа (ячейка предмета получает `ItemInstance`), но только читает его.
6. Маленькому элементу HUD отдельный презентер не нужен: полоска HP — один скрипт, который слушает `HealthChanged` и пишет значение в `ProgressBar`.
7. Модель экран получает так же, как любой узел: через `[Export]` или `Setup(...)` (правило 5 зависимостей).
8. Тема `shared/ui/ui_theme.tres` назначается корням экранов и общих виджетов, а не глобально в настройках проекта; HUD её не использует. Цвета редкостей, сравнения и золота лежат в типе темы `ItemColors`, код читает их через `UiColors`.
9. Общие виджеты (`shared/ui/`) не знают фич: тексты предмета приходят через `IItemTextSource`, адрес ячейки — `Variant`, который задаёт экран.
10. Меню паузы — `CanvasLayer` слоя 5 с `process_mode = Always` (HUD — слой 1, отладочная панель — 10). Пауза — `GetTree().Paused`: мир, волны, способности и усиления стоят, HUD, меню паузы и отладочная панель работают. Можно ли открыть паузу, решает корень захода `Main` (функция, переданная в `PauseMenu.Setup`), ввод ловит само меню.

### Тесты

1. Модульные тесты покрывают только `core/`. Движок для них не нужен.
2. Файл `tests/Stats/StatTests.cs` проверяет `core/Stats/Stat.cs`. Тесты с генератором используют фиксированное зерно.
3. Сцены и узлы проверяются запуском игры по критерию «Готово, когда» из PLAN.md. Тестов сцен (GdUnit4) нет, пока не появится конкретная потребность.

### Документация

1. Вся документация проекта лежит в `docs/` в корне. Это хранилище Obsidian: обычные `.md` со ссылками `[[Имя заметки]]`. В папке лежит `.gdignore`, чтобы Godot её не сканировал. Вход — заметка `Главная.md`.
2. Одна заметка на одну вещь. Папки: `Архитектура/` (сборки, дерево сцены, ввод, слои физики и другое общее устройство), `Механизмы/` (как работает одна игровая механика), `Классы и сцены/` (класс вместе со сценой, корнем которой он служит), `Модели данных/` (`*Def`, `*Spec`, объекты Core, `SaveData` и схема их связей).
3. Правило snake_case на `docs/` не действует: оно нужно файлам, которые попадают в экспорт игры. Заметка о классе называется по классу (`WeaponDef.md`), чтобы работала ссылка `[[WeaponDef]]`. Остальные заметки называются по-русски, как их искал бы человек (`Движение героя.md`). Имена заметок не повторяются: ссылка `[[Имя]]` ищет по всему хранилищу.
4. `docs/` описывает то, что уже сделано в коде. Замысел игры остаётся в DESIGN.md, порядок работ в PLAN.md, правила в этом файле. Заметки на них ссылаются, а не пересказывают. Планы в заметке помечаются как планы.
5. Задача не закончена, пока `docs/` не обновлён: новые модели и механизмы получают заметки, изменённые правятся, удалённые убираются вместе со ссылками на них. Правка `docs/` идёт в том же PR, что и код.
6. Личные настройки Obsidian (`docs/.obsidian/workspace*`) в git не попадают, это записано в `docs/.gitignore`.

### Рабочие правила

1. Файлы под `res://` (кроме `core/` и `tests/`) перемещаются и переименовываются в панели FileSystem редактора Godot: он правит пути и UID.
2. Из командной строки делать `git mv` вместе с соседними `.uid` и `.import`, затем искать старый путь `res://` по `*.tscn`, `*.tres` и `project.godot`.
3. Файлы в `core/` и `tests/` перемещаются свободно.
4. Подпапка внутри фичи заводится, когда файлов становится больше примерно десяти.

Сознательно отложено: пулы объектов, шина событий, готовые аддоны конечных автоматов, DI-контейнеры, локализация, GdUnit4, Git LFS, CI, миграции сохранений (сейчас только поле `version`), папка `addons/`, universal-сборка для Intel-маков, подпись Developer ID и нотаризация.

### Почему так

- **Гибрид вместо `scenes/` + `scripts/`.** Сцена, её скрипт и её части меняются вместе; при раскладке по типу один враг размазан по трём деревьям. Отвергнута и чистая раскладка по фичам с `.tres` внутри: баланс правится пачкой, а данные ссылаются друг на друга поперёк фич (волна → враг → добыча).
- **Отдельная сборка Core вместо папки в одном проекте.** Правило «логика не знает о Godot» проверяет компилятор, а тесты идут без движка. Цена: два лишних `.csproj` и преобразование `Def → Spec`.
- **xUnit вместо GdUnit4.** GdUnit4 запускает тесты внутри движка; для чистой логики это лишнее.
- **snake_case для файлов Godot, PascalCase только для `.cs`.** Экспортированный проект чувствителен к регистру, а файловая система macOS нет.
- **Без шины событий и почти без автозагрузок.** Глобальные объекты скрывают зависимости и переживают смену сцены вместе с подписками.
- **MVP для интерфейса, а не MVC, MVVM или ECS.** Ввод в Godot приходит в узлы `Control`, то есть в вид, а сцена со скриптом корня уже есть пара «вид и презентер». В MVC ввод должен принимать контроллер, а виджеты привязаны к типам модели. Для MVVM в Godot нет привязки данных, её пришлось бы писать самим ради пяти экранов. ECS идёт против дерева узлов и окупается на тысячах объектов, а у нас десятки врагов на волну.
