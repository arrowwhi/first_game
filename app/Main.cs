using System;
using Game.Arenas;
using Game.Core.Items;
using Game.Core.Progression;
using Game.DevTools;
using Game.Hud;
using Game.Items;
using Game.Player;
using Game.Run;
using Game.Shared;
using Godot;

namespace Game.App;

/// <summary>
/// Корень главной сцены: собирает заход шага 3. Шаг 14: берёт уровень по выбору лагеря (Session.SelectedLevelId)
/// из своего списка, ставит его арену (LevelDef.Arena) под узел Stage и отдаёт заходу уровень и точки появления арены.
/// Ставит героя в точку старта арены, подключает HUD
/// к здоровью, щиту и слотам оружия героя и к заходу, запускает заход и по просьбе HUD перезапускает его перезагрузкой сцены.
/// Снаряды и удары по площади оружия героя кладутся в узел Projectiles.
/// Врагов создаёт заход (RunController и его WaveSpawner), состоянием захода владеет он же.
/// После поражения враги сами уходят в покой (Idle по смерти цели): их обработка не выключается.
/// Подключает к характеристикам героя отладочную панель (F3 или `); в собранном приложении (не отладочная сборка)
/// убирает её (шаг 12).
/// Шаг 8: подключает к HUD ману героя и способности захода (значки Q/E, выбор способности в перерыве), зелье маны из добычи — к мане героя.
/// Шаг 9: подключает добычу захода (LootController) к смертям врагов и к HUD, а накопленное за заход переносит
/// в профиль автозагрузки Session.
/// Шаг 9: герой живёт на профиле — связка HeroProfileBinder берёт из него характеристики, оружие и щит; опыт за
/// убийства сразу начисляется в профиль (DESIGN.md, 6.2: при поражении опыт остаётся), HUD сообщает о новом уровне.
/// Шаг 10: по кнопке HUD «В лагерь» уходит в лагерь (SceneRouter), по победе отмечает в профиле Session
/// пройденную ступень выбранного уровня.
/// Шаг 11: передаёт заходу ступень (Session.SelectedTier, без Session — 1) и её множители врагов, опыт за убийство
/// умножает на множитель опыта ступени. Добыче передаёт параметры той же ступени: пол редкости и множитель золота.
/// Шаг 13: ставит герою приём на ПКМ его класса (HeroClassDef.SecondaryMove) и подключает к HUD перекат и барьер;
/// модель героя — тоже из данных класса (HeroClassDef.Model: рыцарь, разбойник, маг).
/// Подсказка управления в HUD: галочку «Подсказки управления» из настроек передаёт вместе с галочками отклика.
/// Шаг 12: подключает слушатель звука боя (RunSounds) к автозагрузке Sound и меняет музыку: бой при входе, трек босса
/// при его появлении, после победы или поражения — спокойный фон меню и лагеря. Шаг 14: слушателю звука передаётся и поток
/// комнат (звуки дверей и перехода), а в бесконечном режиме каждая новая комната возвращает боевой трек после босса.
/// Шаг 14: путь по уровню. У уровня с набором комнат (LevelDef.Rooms) Stage отдаётся потоку комнат (RoomFlowController):
/// он ставит первую комнату и героя, дальше меняет комнаты сам. Заходу передаются правила ступеней и зерно бесконечного
/// режима (SetupEndless) вместо SetupTier. Перед каждой волной бесконечного режима опыт и добыча переходят на ступень
/// глубины (EndlessRules.TierAt, LootController.SetLootTier), на каждой зачистке рекорд пишется в профиль
/// (HeroProfile.RecordEndlessDepth; на диск его пишет лагерь, как всё остальное). При выходе героя через дверь лежащая
/// добыча подбирается сама (LootController.CollectRemaining), после переноса героя камера встаёт на него без доезда
/// (FollowCamera.SnapToTarget). Уровень без комнат идёт на арене, как раньше.
/// Дерево талантов (DESIGN.md, 6.7): отдаёт заходу постоянную раскладку класса из профиля (RunController.SetupTalents),
/// HUD — названия узлов (HeroClassDef.Talents), а опыт за убийство до множителя ступени — ещё и в очки захода.
/// </summary>
public partial class Main : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private HudRoot _hud = null!;
    [Export] private RunController _run = null!;
    [Export] private DebugPanel _debugPanel = null!;

    // ---------- Уровень и арена (шаг 14) ----------

    /// <summary>Куда ставится арена уровня. Пустой Node3D главной сцены.</summary>
    [Export] private Node3D _stage = null!;

    /// <summary>
    /// Уровни, которые может выбрать лагерь: уровень захода ищется здесь по Session.SelectedLevelId.
    /// Явный список, а не сканирование папки (CLAUDE.md, «Данные», правило 5).
    /// </summary>
    [Export] private Godot.Collections.Array<LevelDef> _levels = new();

    /// <summary>
    /// Уровень сцены по умолчанию: когда Session нет, уровень в ней не выбран или выбранного Id нет в списке _levels.
    /// </summary>
    [Export] private LevelDef? _defaultLevel;

    /// <summary>Поток комнат захода (узел RoomFlow сцены run.tscn). Настраивается только у уровня с комнатами.</summary>
    [Export] private RoomFlowController _roomFlow = null!;

    /// <summary>
    /// Зерно бесконечного режима: 0 — случайное при каждом запуске; не 0 — одна и та же цепочка комнат (это зерно)
    /// и один и тот же состав врагов (зерно + 1) для проверок.
    /// </summary>
    [Export] private int _endlessSeed;

    /// <summary>Куда оружие героя кладёт снаряды и удары по площади: живёт столько же, сколько сцена, переживает смену оружия.</summary>
    [Export] private Node3D _projectilesRoot = null!;

    // ---------- Добыча (шаг 9) ----------

    [Export] private LootController _loot = null!;

    /// <summary>Куда кладутся монеты, зелья, усиления и предметы на арене.</summary>
    [Export] private Node3D _pickupsRoot = null!;

    [Export] private ItemDatabaseDef _itemDatabase = null!;
    [Export] private LootTableMapDef _lootMap = null!;

    /// <summary>Зерно добычи захода. 0 — случайное при каждом запуске сцены; не 0 — одинаковая добыча для проверок.</summary>
    [Export] private ulong _lootSeed;

    // ---------- Профиль в заходе (шаг 9) ----------

    [Export] private HeroProfileBinder _profileBinder = null!;

    /// <summary>
    /// Правила профиля по умолчанию: только когда автозагрузки Session нет (прямой запуск сцены вне проекта).
    /// Тогда профиль создаётся тем же путём, что новая игра (HeroProfile.CreateNew), классом по умолчанию из правил
    /// (воин: меч и щит).
    /// </summary>
    [Export] private ProfileRulesDef _defaultProfileRules = null!;

    // Профиль, на котором живёт герой этого захода: Session.Profile или профиль по умолчанию.
    private HeroProfile _profile = null!;

    // Параметры ступени захода (шаг 11): множитель опыта нужен при каждом убийстве.
    private TierSpec _tier = null!;

    // Перезагрузка уже стоит в очереди: второе нажатие в том же кадре не ставит вторую.
    private bool _restartQueued;

    public override void _Ready()
    {
        // Дети уже прошли _Ready (сначала дети, потом родитель): герой, заход и HUD готовы.
        // Заход к этому моменту и в дереве: StartRun проверяет это.
        // Профиль — первым: бесконечному режиму нужны правила ступеней профиля ещё при постановке первой комнаты.
        // Профиль до HUD и панели: связка меняет оружие и щит героя, а они читают уже итог.
        _profile = ResolveProfile();
        // Арена или первая комната уровня — до всего остального: герою нужна точка старта, заходу — уровень и точки появления.
        SetupLevel();
        _hero.ProjectileParent = _projectilesRoot;

        HeroClassDef? heroClass = FindHeroClass();
        // Модель класса — до связки с профилем: оружие профиля сразу садится в руку новой модели.
        _hero.SetupModel(heroClass?.Model);
        _profileBinder.Setup(_hero, _profile, _itemDatabase);
        // Шаг 13: приём на ПКМ — из данных класса героя (блок щитом, перекат, барьер).
        _hero.SetupMove(heroClass?.SecondaryMove);
        // Ступень — до HUD: он показывает её номер при подключении к заходу.
        SetupTier();

        // Очки талантов захода поверх постоянной раскладки класса — до HUD: он подписывается на них вместе с заходом.
        _run.SetupTalents(_profile.Talents, heroClass?.Talents);
        _hud.SetupTalents(heroClass?.Talents);

        // Порядок важен: подписчики до StartRun, потому что первые сигналы волны 1 приходят внутри него.
        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        _hud.SetupDodgeRoll(_hero.DodgeRoll);
        _hud.SetupBarrier(_hero.Barrier);
        _hud.SetupWeapons(_hero);
        _hud.SetupRun(_run);
        // Шаг 8: мана героя и значки способностей Q/E. Экран выбора способности HUD подключает вместе с заходом.
        _hud.SetupMana(_hero.Mana);
        if (_run.Abilities != null)
            _hud.SetupAbilities(_run.Abilities);
        // Кнопка «В лагерь» на панели исхода: её сигнал слушает только Main, в тестовых сценах она скрыта.
        _hud.SetCampAvailable(true);
        SetupDebugPanel();
        _hud.SetupProgress(_profile.HeroLevel);
        // Шаг 14: поток комнат и рекорд бесконечного режима (заготовки HUD комнат).
        if (_roomFlow.IsSetUp)
            _hud.SetupRooms(_roomFlow);
        _hud.SetupRecord(_profile.EndlessBest);
        // HUD и заход — дочерние узлы и живут столько же, сколько Main. Отписка в _ExitTree — для симметрии
        // с подпиской: если Main когда-нибудь вынут из дерева, они не позовут его зря.
        _hud.RestartRequested += OnRestartRequested;
        _hud.CampRequested += OnCampRequested;
        _run.RunWon += OnRunWon;

        SetupLoot();
        // Шаг 14: ступень глубины, рекорд, подбор при выходе и камера — после добычи, до StartRun (волна 1 — внутри него).
        SetupEndlessRun();
        // Шаг 8: зелье маны из добычи пополняет ману героя (группа метода, сигнатура совпадает: float).
        _loot.ManaPotionPicked += _hero.Mana.RestoreFraction;

        // Шаг 12: настройки игры и меню паузы (раздел «Пауза» ниже).
        SetupPause();
        // Шаг 12: звук и музыка — до StartRun, чтобы прозвучало начало волны 1 (раздел «Звук» ниже).
        SetupSound();

        _run.StartRun();
    }

    public override void _ExitTree()
    {
        _hud.RestartRequested -= OnRestartRequested;
        _hud.CampRequested -= OnCampRequested;
        _run.RunWon -= OnRunWon;

        // Сцену убирают (перезапуск, выход): подобранное за заход не должно пропасть.
        TransferLoot();
        // Заход сыгран: лагерь при входе обновит ассортимент магазина (флаг только в памяти Session).
        // GetNodeOrNull, как в TransferLoot: при закрытии игры автозагрузки может уже не быть.
        Session? session = GetNodeOrNull<Session>(Session.AutoloadPath);
        if (session != null)
            session.ShopRestockDue = true;
        _run.EnemyDied -= _loot.DropFor;
        _run.EnemyDied -= AddExperience;
        _run.RunWon -= TransferLoot;
        _run.RunLost -= TransferLoot;
        _loot.ManaPotionPicked -= _hero.Mana.RestoreFraction;
        if (_run.IsEndless)
        {
            _run.WaveStarted -= OnEndlessWaveStarted;
            _run.WaveCleared -= OnEndlessWaveCleared;
        }
        if (_roomFlow.IsSetUp)
        {
            _roomFlow.RoomLeaving -= OnRoomLeaving;
            _roomFlow.RoomEntered -= OnRoomEntered;
        }
        // Подписки музыки есть, только если SetupSound нашёл автозагрузку: отписка от неподключённого сигнала — ошибка.
        if (_sound != null)
        {
            _run.EnemySpawned -= OnEnemySpawnedForMusic;
            _run.RunWon -= OnRunEndedForMusic;
            _run.RunLost -= OnRunEndedForMusic;
            if (_roomFlow.IsSetUp)
                _roomFlow.RoomEntered -= OnRoomEnteredForMusic;
        }
    }

    // Отладочная панель есть только в отладочной сборке: в редакторе и при запуске из терминала
    // (godot-mono --path .). В собранном приложении (экспорт release) панель удаляется вместе со своим
    // действием F3 или `, и её Setup не вызывается. Сцена панели в сборку всё равно попадает: на неё ссылается main.tscn.
    // OS.IsDebugBuild() — проверка во время выполнения, а не #ifdef NDEBUG в C++: код панели компилируется
    // в обе сборки, выбрасывается только узел.
    private void SetupDebugPanel()
    {
        if (!OS.IsDebugBuild())
        {
            _debugPanel.QueueFree();
            return;
        }

        // Строка «Последний удар» панели — по Hero.DamageDealt: удары любого оружия героя, меча и снарядов.
        // Панель не зависит от паузы: у неё process_mode = Always.
        _debugPanel.Setup(_hero.Stats, _hero);
        _debugPanel.SetupProfile(_profile, _itemDatabase);
    }

    private void OnRestartRequested()
    {
        // Две отложенные перезагрузки подряд: вторая застала бы дерево без текущей сцены и дала бы ошибку движка.
        if (_restartQueued)
            return;
        _restartQueued = true;

        // Подобранное после победы (добыча последнего врага) переносится здесь, до перезагрузки сцены.
        TransferLoot();

        // Всё состояние захода живёт в сцене, автозагрузок нет: новый заход — это перезагрузка сцены.
        // ReloadCurrentScene сразу вынимает текущую сцену из дерева, а сигнал пришёл посреди обработки
        // нажатия кнопки HUD. CallDeferred откладывает вызов до конца кадра (в C++ — лямбда в очереди главного цикла).
        GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
    }

    // ---------- Уровень и арена (шаг 14) ----------

    // Уровень по выбору лагеря, его арена под Stage, герой в точку старта арены. Уровень, которого нет в списке
    // (или выбор без Session), — уровень сцены по умолчанию. Отдельного предупреждения о такой подмене нет:
    // о несовпадении с выбором лагеря сообщают SetupTier («заход идёт на ступени 1») и OnRunWon («ступень не отмечена»).
    private void SetupLevel()
    {
        LevelDef? level = ResolveLevel();
        if (level == null)
        {
            // Пустое поле сцены: заход не начнётся — без арены у него нет точек появления, StartRun сообщит об этом.
            GD.PushError($"{Name}: уровень не выбран и уровень сцены по умолчанию (_defaultLevel) не задан, арены нет.");
            return;
        }
        _run.SetupLevel(level);

        // Шаг 14: уровень из комнат — Stage отдаётся потоку комнат, он сам ставит первую комнату и героя.
        if (level.Rooms != null)
        {
            SetupRooms(level, level.Rooms);
            return;
        }

        if (level.Arena == null)
        {
            GD.PushError($"{Name}: у уровня {level.Id} не задана сцена арены (LevelDef.Arena), арены нет.");
            return;
        }

        Node instance = level.Arena.Instantiate();
        // «is not Arena arena» — проверка типа с объявлением переменной, как dynamic_cast<Arena*> с проверкой на nullptr.
        if (instance is not Arena arena)
        {
            // Корень не того класса: узел вне дерева удаляется сразу (Free, а не QueueFree — в дереве его нет).
            instance.Free();
            // Без арены заход не начнётся: StartRun сообщит, что у него нет точек появления.
            GD.PushError($"{Name}: корень сцены арены {level.Arena.ResourcePath} уровня {level.Id} — не Arena, арены нет.");
            return;
        }

        _stage.AddChild(arena);
        _run.SetSpawnPoints(arena.SpawnPoints);
        _hero.GlobalPosition = arena.HeroStart.GlobalPosition;
    }

    // Бесконечный режим на комнатах: правила ступеней профиля и зерно — заходу, Stage и набор комнат — потоку.
    // Ошибки данных пишут сами SetupEndless/StartRun и RoomFlowController.Setup: без комнаты у захода нет точек
    // появления, и StartRun его не начнёт.
    private void SetupRooms(LevelDef level, RoomPoolDef pool)
    {
        int seed = _endlessSeed != 0 ? _endlessSeed : Random.Shared.Next(1, int.MaxValue - 1);
        if (level.Endless != null)
            _run.SetupEndless(_profile.Tiers.Rules, seed + 1);
        _roomFlow.Setup(_run, _hero, _stage, pool, seed);
        // При смене комнаты поток убирает детей Projectiles и Pickups, а снаряды врагов — из корня сцены (Enemy.AddToWorld).
        _roomFlow.SetCleanupRoots(new Godot.Collections.Array<Node> { _projectilesRoot, _pickupsRoot }, this);
    }

    // null — только если _defaultLevel в сцене не задан.
    private LevelDef? ResolveLevel()
    {
        string selectedId = GetNodeOrNull<Session>(Session.AutoloadPath)?.SelectedLevelId ?? "";
        if (selectedId.Length > 0)
        {
            foreach (LevelDef level in _levels)
            {
                if (level != null && level.Id == selectedId)
                    return level;
            }
        }
        return _defaultLevel;
    }

    // ---------- Добыча (шаг 9) ----------

    // Добыча захода: новый заход с чистой ареной, без усилений, со свободными ячейками рюкзака профиля.
    // Смерть врага (сигнал захода) → бросок и раскладка добычи; итог захода → перенос накопленного в профиль.
    private void SetupLoot()
    {
        Backpack backpack = _profile.Backpack;
        // 0 — случайное зерно: Random.Shared — общий генератор .NET с зерном от времени, как std::random_device.
        ulong seed = _lootSeed != 0 ? _lootSeed : (ulong)Random.Shared.NextInt64(1, long.MaxValue);

        // Класс героя на момент захода: добыча чаще своего класса (DESIGN.md, 6.6).
        _loot.Setup(_hero, _hero.Health, _hero.Stats, _pickupsRoot, _itemDatabase, _lootMap,
            _run.Tier, _tier, seed, backpack.FreeSlots, _profile.Class, _profile.Rules.OwnClassItemChance);
        _hud.SetupLoot(_loot);

        // Группа метода (_loot.DropFor) подписывается на сигнал напрямую: сигнатура совпадает (string, Vector3).
        _run.EnemyDied += _loot.DropFor;
        // Опыт по той же карте таблиц, что и добыча; после добычи, чтобы порядок бросков не зависел от опыта.
        _run.EnemyDied += AddExperience;
        _run.RunWon += TransferLoot;
        _run.RunLost += TransferLoot;
    }

    /// <summary>
    /// Переносит накопленное за заход в профиль: золото в кошелёк, предметы в рюкзак. DESIGN.md, 3: после поражения
    /// ничего не теряется. Вызывается при победе, при поражении, перед перезапуском и при выходе сцены из дерева;
    /// повторный вызов переносит только подобранное после прошлого (TakeRunLoot обнуляет накопленное), поэтому
    /// ничего не теряется и не удваивается. На диск не пишет: сохраняет лагерь (DESIGN.md, 10).
    /// </summary>
    private void TransferLoot()
    {
        if (!_loot.IsSetUp)
            return;

        RunLootTaken taken = _loot.TakeRunLoot();
        if (taken.IsEmpty)
            return;

        // Профиль — объект C#, а не узел: он жив, даже если при закрытии игры автозагрузка ушла из дерева раньше сцены.
        _profile.Wallet.Add(taken.Gold);
        foreach (ItemInstance item in taken.Items)
        {
            // Места хватает: вместимость рюкзака захода — свободные ячейки профиля на старте. Отказ — ошибка сборки.
            if (!_profile.Backpack.TryAdd(item))
                GD.PushError($"{Name}: предмет {item.Base.Id} не поместился в рюкзак профиля и потерян.");
        }
    }

    // ---------- Лагерь (шаг 10) ----------

    private void OnRunWon()
    {
        // Прямой запуск сцены (без меню и лагеря): уровень не выбран, отмечать нечего.
        if (GetNodeOrNull<Session>(Session.AutoloadPath) is not { } session || session.SelectedLevelId.Length == 0)
            return;

        // Лагерь выбрал один уровень, а заход прошёл другой: такую ступень отмечать нельзя.
        string runLevelId = _run.Level?.Id ?? "";
        if (session.SelectedLevelId != runLevelId)
        {
            GD.PushWarning($"{Name}: уровень захода {runLevelId} не совпадает с выбранным в лагере "
                + $"{session.SelectedLevelId}, ступень не отмечена.");
            return;
        }

        // Пройденная ступень открывает следующую (DESIGN.md, 9). На диск не пишет: сохранит лагерь при возврате.
        // Ступень выбрана через TrySelectRun и потому открыта: исключения MarkCleared здесь не ожидаются.
        if (session.Profile.Tiers.MarkCleared(session.SelectedLevelId, session.SelectedTier))
            GD.Print($"{Name}: пройдена ступень {session.SelectedTier} уровня {session.SelectedLevelId}, открыта следующая.");
    }

    private void OnCampRequested()
    {
        // Тот же флаг, что у перезапуска: перезапуск и лагерь в одном кадре дали бы две смены сцены.
        if (_restartQueued)
            return;
        _restartQueued = true;

        // SceneRouter сам откладывает смену сцены до конца кадра и не даёт поставить вторую. Добыча захода
        // переносится в профиль в _ExitTree, когда сцену вынут из дерева, — раньше, чем лагерь сохранит игру при входе.
        GetNode<SceneRouter>(SceneRouter.AutoloadPath).GoToCamp();
    }

    // ---------- Ступень сложности (шаг 11) ----------

    // Ступень выбрана в лагере (Session.TrySelectRun проверил, что она открыта); без Session — ступень 1.
    // Выбор относится к уровню SelectedLevelId: заход другого уровня (или без выбора) идёт на ступени 1,
    // как OnRunWon не отмечает ступень при таком несовпадении. Добыча берёт ту же ступень (_run.Tier).
    // Числа ступени — из правил профиля: те же, по которым лагерь открывает ступени.
    private void SetupTier()
    {
        DifficultyRules rules = _profile.Tiers.Rules;
        // Шаг 14: у бесконечного режима ступень не выбирается, а растёт с глубиной (OnEndlessWaveStarted).
        // До первой волны — ступень глубины 1.
        if (_run.IsEndless)
        {
            _tier = _run.EndlessRules?.TierAt(1) ?? rules.Tier(1);
            return;
        }

        Session? session = GetNodeOrNull<Session>(Session.AutoloadPath);
        string runLevelId = _run.Level?.Id ?? "";
        int tier = session != null && session.SelectedLevelId == runLevelId ? session.SelectedTier : 1;
        if (session != null && session.SelectedLevelId.Length > 0 && session.SelectedLevelId != runLevelId)
            GD.PushWarning($"{Name}: уровень захода {runLevelId} не совпадает с выбранным в лагере "
                + $"{session.SelectedLevelId}, заход идёт на ступени 1.");
        if (tier < 1 || tier > rules.MaxTier)
        {
            GD.PushError($"{Name}: ступени {tier} нет в правилах (1–{rules.MaxTier}), заход идёт на ступени 1.");
            tier = 1;
        }

        _tier = rules.Tier(tier);
        _run.SetupTier(tier, _tier.EnemyHealthMultiplier, _tier.EnemyDamageMultiplier);
    }

    // ---------- Профиль в заходе (шаг 9) ----------

    // Профиль автозагрузки; без неё (прямой запуск сцены) — новый профиль по правилам по умолчанию.
    private HeroProfile ResolveProfile()
    {
        if (GetNodeOrNull<Session>("/root/Session") is { } session)
            return session.Profile;
        ProfileRules rules = _defaultProfileRules.ToSpec();
        return HeroProfile.CreateNew(rules, _itemDatabase.BuildCatalog(), rules.DefaultClass);
    }

    // Данные класса героя профиля: из правил Session, а без неё — из правил по умолчанию (как сам профиль).
    private HeroClassDef? FindHeroClass()
    {
        HeroClassDef? def = GetNodeOrNull<Session>(Session.AutoloadPath) is { } session
            ? session.FindClass(_profile.Class)
            : _defaultProfileRules.FindClass(_profile.Class);
        if (def == null)
            GD.PushError($"{Name}: класса {_profile.Class} нет в правилах профиля: приёма на ПКМ нет, модель из сцены героя.");
        return def;
    }

    // Опыт за убийство — сразу в профиль, без накопления за заход: при поражении он не теряется (DESIGN.md, 6.2).
    // Новый уровень покажет HUD по событию HeroLevel.LeveledUp; очки раскладываются в лагере.
    private void AddExperience(string enemyId, Vector3 position)
    {
        int runExperience = _loot.ExperienceFor(enemyId);
        // Временные очки талантов — от опыта до множителя ступени: на высокой ступени их столько же (DESIGN.md, 6.7).
        _run.AddTalentExperience(runExperience);
        int experience = _tier.ScaleExperience(runExperience);
        if (experience > 0)
            _profile.HeroLevel.AddExperience(experience);
    }

    // ---------- Бесконечный режим (шаг 14) ----------

    private void SetupEndlessRun()
    {
        if (_run.IsEndless)
        {
            _run.WaveStarted += OnEndlessWaveStarted;
            _run.WaveCleared += OnEndlessWaveCleared;
        }

        if (_roomFlow.IsSetUp)
        {
            _roomFlow.RoomLeaving += OnRoomLeaving;
            _roomFlow.RoomEntered += OnRoomEntered;
        }
    }

    // Волна N — комната на глубине N: опыт и добыча этой комнаты — по ступени глубины (множитель опыта, пол редкости,
    // множитель золота, уровень предметов). До смертей врагов: WaveStarted приходит раньше первого появления.
    private void OnEndlessWaveStarted(int wave, int totalWaves)
    {
        if (_run.EndlessRules is not { } rules)
            return;
        _tier = rules.TierAt(wave);
        _loot.SetLootTier(rules.ItemLevelAt(wave), _tier);
    }

    // Зачищена комната N: пройдено N комнат. Рекорд — в профиль сразу, чтобы не потерять его при выходе через паузу;
    // на диск его запишет лагерь.
    private void OnEndlessWaveCleared(int wave, int totalWaves)
    {
        if (_profile.RecordEndlessDepth(wave))
            GD.Print($"{Name}: новый рекорд бесконечного режима — {wave} комнат.");
    }

    // Герой уходит через дверь: лежащие золото и предметы подбираются сами (зелья и усиления пропадают). Добыча последнего
    // врага к этому кадру уже появилась, даже если выходы открылись в кадре его смерти (пул способностей исчерпан,
    // выбора нет): зона двери включается отложенно и ловит героя не раньше следующего кадра физики.
    private void OnRoomLeaving(int exitSide)
    {
        _loot.CollectRemaining();
    }

    // Герой перенесён на точку входа новой комнаты (тот же кадр физики): камера встаёт над ним без доезда.
    private void OnRoomEntered(int depth, int entrySide)
    {
        _camera.SnapToTarget();
    }

    // ---------- Пауза (шаг 12) ----------

    // Полное имя типа вместо using Game.Menu: блок паузы целиком в этом разделе.
    [Export] private Game.Menu.PauseMenu _pauseMenu = null!;
    // Камера захода: ей передаётся галочка «Тряска камеры».
    [Export] private FollowCamera _camera = null!;

    // Меню паузы — дочерний узел и живёт столько же, сколько Main: отписка не нужна. Паузу дерева на выходе
    // со сцены снимает само меню (_ExitTree), а SceneRouter снимает её перед каждой сменой сцены.
    private void SetupPause()
    {
        // Настройки (громкость, окно, клавиши) читаются один раз за запуск; при прямом запуске сцены меню их не читало.
        Game.Menu.GameSettings.EnsureLoaded();

        // «В лагерь» — только для захода из лагеря (уровень выбран в Session), как отметка ступени в OnRunWon.
        // При прямом запуске сцены заход на диск не пишет, и лагерь, который сохраняет при входе, не открываем.
        bool fromCamp = GetNodeOrNull<Session>(Session.AutoloadPath) is { SelectedLevelId.Length: > 0 };
        _pauseMenu.Setup(CanPause, fromCamp);
        _pauseMenu.CampRequested += OnCampRequested;
        _pauseMenu.MainMenuRequested += OnMainMenuRequested;

        // Галочки отклика на попадание, полосок здоровья врагов и подсказок управления: HUD и камера — соседние фичи меню, поэтому значения
        // из GameSettings им передаёт корень захода — при входе и после каждого изменения в настройках из паузы
        // (галочка или клавиша: подсказка управления показывает клавиши).
        ApplyGameplaySettings();
        _pauseMenu.GameplaySettingsChanged += ApplyGameplaySettings;
    }

    private void ApplyGameplaySettings()
    {
        _hud.HitFeedback.DamageNumbersEnabled = Game.Menu.GameSettings.DamageNumbers;
        _hud.HitFeedback.HitEffectsEnabled = Game.Menu.GameSettings.HitEffects;
        _hud.EnemyHealthBars.Enabled = Game.Menu.GameSettings.EnemyHealthBars;
        _camera.ShakeEnabled = Game.Menu.GameSettings.CameraShake;
        _hud.ControlsTip.Enabled = Game.Menu.GameSettings.ControlHints;
        _hud.ControlsTip.RefreshKeys();
    }

    // Пауза не открывается на панели исхода (победа, поражение) и когда сцена уже уходит (перезапуск, смена экрана).
    private bool CanPause()
    {
        if (_restartQueued || _run.State is RunState.Won or RunState.Lost)
            return false;
        return GetNodeOrNull<SceneRouter>(SceneRouter.AutoloadPath) is not { IsChanging: true };
    }

    private void OnMainMenuRequested()
    {
        if (_restartQueued)
            return;
        _restartQueued = true;
        // Добыча переносится в профиль в _ExitTree, как при уходе в лагерь; на диск её запишет только лагерь.
        GetNode<SceneRouter>(SceneRouter.AutoloadPath).GoToMainMenu();
    }

    // ---------- Звук (шаг 12) ----------

    // Слушатель боя: переводит сигналы захода, героя и добычи в звуки. Узел сцены захода.
    [Export] private RunSounds _sounds = null!;

    // Автозагрузка звука; null — её нет (проверочное дерево без автозагрузок): тогда заход идёт без звука.
    private Sound? _sound;

    private void SetupSound()
    {
        _sound = GetNodeOrNull<Sound>(Sound.AutoloadPath);
        if (_sound == null)
            return;

        // Слушатель — фича run и автозагрузку видеть не может: получает её интерфейсом ISoundSink.
        // Поток комнат — только у уровня с комнатами; на арене слушатель его не получает.
        _sounds.Setup(_run, _roomFlow.IsSetUp ? _roomFlow : null, _loot, _hero, _profile.HeroLevel, _sound);

        _sound.PlayMusic(SoundIds.MusicBattle);
        _run.EnemySpawned += OnEnemySpawnedForMusic;
        _run.RunWon += OnRunEndedForMusic;
        _run.RunLost += OnRunEndedForMusic;
        if (_roomFlow.IsSetUp)
            _roomFlow.RoomEntered += OnRoomEnteredForMusic;
    }

    // Шаг 14: в бесконечном режиме после комнаты босса заход идёт дальше, а победы, которая сменила бы трек, нет.
    // Боевой трек возвращает вход в следующую комнату: смена идёт под чёрным экраном, вместе со сменой комнаты, а трек
    // босса доигрывает зачистку и выбор способности. Вход в обычную комнату после обычной ничего не меняет: тот же
    // трек не перезапускается (Sound.PlayMusic).
    private void OnRoomEnteredForMusic(int depth, int entrySide)
    {
        _sound?.PlayMusic(SoundIds.MusicBattle);
    }

    // Босс появился (EnemyDef.IsBoss, как полоска босса в HUD) — его трек. Обычные враги музыку не меняют.
    private void OnEnemySpawnedForMusic(Game.Enemies.Enemy enemy)
    {
        if (enemy.Def is { IsBoss: true })
            _sound?.PlayMusic(SoundIds.MusicBoss);
    }

    // Исход захода: бой кончился, звучит спокойный фон меню и лагеря. Переход в лагерь его не перезапускает,
    // а «Начать заново» перезагрузит сцену, и Main снова включит боевой трек.
    private void OnRunEndedForMusic()
    {
        _sound?.PlayMusic(SoundIds.MusicMenu);
    }
}
