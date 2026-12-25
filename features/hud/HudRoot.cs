using Game.Abilities;
using Game.Core.Progression;
using Game.Enemies;
using Game.Items;
using Game.Player;
using Game.Run;
using Game.Shared;
using Godot;

namespace Game.Hud;

/// <summary>
/// Корень HUD и его презентер: здоровье героя, прочность щита, слоты оружия, счётчик волны и врагов, стрелки на врагов за кадром,
/// панель перерыва с кнопкой «дальше» и панель исхода (смерть, поражение, победа) с кнопками перезапуска и «В лагерь».
/// Модели (HealthComponent и RunController) только читает; заход меняет единственным вызовом StartNextWave()
/// по кнопке, сцену сам не перезагружает и не меняет: просит об этом сигналами RestartRequested и CampRequested.
/// Шаг 8: полоска маны (ManaBar), значки Q/E (AbilitySlotsBar) и экран выбора способности (AbilityChoiceScreen,
/// свой презентер). Пока в перерыве идёт выбор способности, панель «Дальше» скрыта: она появляется
/// по RunController.AbilityChoicesFinished. Счётчик дополнительных жизней (ExtraLivesCounter) рядом с HP
/// получает того же героя, что и строка слотов оружия (SetupWeapons).
/// Шаг 7: полоска здоровья босса (BossHealthBar). Босса HUD узнаёт по RunController.EnemySpawned (EnemyDef.IsBoss)
/// и передаёт полоске его здоровье и имя; подписки на здоровье держит и снимает сама полоска.
/// Шаг 11: рядом со строкой волны — ступень сложности захода (RunController.Tier).
/// Шаг 13: полоски переката и барьера (приёмы на ПКМ лучника и мага) на месте полоски щита.
/// Шаг 12: отклик на попадание (HitFeedback, свой презентер) получает героя вместе со слотами оружия и каждого врага
/// по EnemySpawned; подписки держит и снимает сам.
/// Подсказка управления (ControlsTip): видна с начала захода до волны 1 и первые секунды волны 1, с волны 2 и на
/// панели исхода скрыта. Когда её показывать, HUD решает по тем же сигналам захода, что счётчик волны; приём героя
/// для её строки ПКМ берёт у того же героя, что строка слотов оружия (SetupWeapons). Галочку «Подсказки управления»
/// ставит корень захода (ControlsTip.Enabled).
/// Полоски здоровья над ранеными врагами (EnemyHealthBars, один рисовальщик на весь экран) получают каждого врага
/// по тому же EnemySpawned, что отклик на попадание; ссылок на врагов дольше кадра не держат. Галочку «Полоски здоровья
/// врагов» ставит корень захода (EnemyHealthBars.Enabled).
/// Шаг 14 (заготовка для линии HUD комнат): в бесконечном режиме (RunController.IsEndless) вместо «Волна N / M» —
/// «Комната N», ступени нет, на панели исхода — число пройденных комнат и рекорд. Если волну начинает поток комнат
/// (RunController.WavesStartedByRoomFlow), панели «Дальше» нет: дальше герой уходит через дверь. Поток и рекорд
/// подключаются SetupRooms и SetupRecord.
/// </summary>
public partial class HudRoot : CanvasLayer
{
    // Слушает корень игровой сцены и перезапускает игру.
    [Signal] public delegate void RestartRequestedEventHandler();

    // Игрок нажал «В лагерь» на панели исхода. Слушает корень игровой сцены и переходит в лагерь.
    [Signal] public delegate void CampRequestedEventHandler();

    // Какой исход сейчас на панели. None — панель скрыта.
    private enum Outcome { None, Death, Defeat, Victory }

    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    // HealthComponent? — ссылка, которая может быть null; без ? компилятор предупреждал бы о null (как T* против T& в C++).
    [Export] private HealthComponent? _health;
    [Export] private RunController? _run;
    [Export] private Shield? _shield;
    [Export] private DodgeRoll? _dodgeRoll;
    [Export] private Barrier? _barrier;
    [Export] private Hero? _weaponsOwner;

    // Показывать ли «В лагерь» на панели исхода. По умолчанию нет: в тестовых сценах сигнал CampRequested
    // никто не слушает, и кнопка молча ничего бы не делала. Включает корень сцены захода.
    [Export] private bool _campAvailable;

    private ProgressBar _healthBar = null!;
    private Label _healthLabel = null!;

    private Control _waveCounter = null!;
    private Label _waveLabel = null!;
    private Label _enemiesLabel = null!;
    private Label _tierLabel = null!;

    private OffscreenArrows _arrows = null!;

    // Полоска щита сама слушает щит и сама отписывается: HUD только передаёт ей модель.
    private ShieldBar _shieldBar = null!;

    // Шаг 13: перекат и барьер — приёмы на ПКМ лучника и мага. Полоски на месте полоски щита (видна одна: приём у
    // героя один), сами слушают свой приём и сами отписываются.
    private DodgeRollBar _dodgeRollBar = null!;
    private BarrierBar _barrierBar = null!;

    // Строка слотов оружия сама слушает героя и сама отписывается, как полоска щита.
    private WeaponSlotsBar _weaponSlotsBar = null!;

    // Шаг 8: мана, значки Q/E и экран выбора. Виджеты сами слушают свои модели, HUD только передаёт их.
    private ManaBar _manaBar = null!;
    private AbilitySlotsBar _abilitySlotsBar = null!;
    private AbilityChoiceScreen _abilityChoiceScreen = null!;
    private ManaComponent? _mana;
    private RunAbilitiesController? _abilities;
    private ExtraLivesCounter _extraLives = null!;

    // Шаг 7: полоска босса сама слушает здоровье босса и сама отписывается, HUD только передаёт его.
    private BossHealthBar _bossHealthBar = null!;

    // Шаг 12: отклик на попадание (цифры урона, вспышки, тряска) — свой презентер, HUD передаёт ему героя и врагов.
    private HitFeedback _hitFeedback = null!;

    /// <summary>Отклик на попадание: переключатели цифр урона и вспышек (шаг 12).</summary>
    public HitFeedback HitFeedback => _hitFeedback;

    // Полоски здоровья над ранеными врагами: виджет сам опрашивает здоровье врагов, HUD только передаёт их.
    private EnemyHealthBars _enemyHealthBars = null!;

    /// <summary>Полоски здоровья над ранеными врагами: галочка настроек и проверки.</summary>
    public EnemyHealthBars EnemyHealthBars => _enemyHealthBars;

    // Подсказка управления: сама считает свои секунды, HUD говорит ей, когда показаться и когда скрыться.
    private ControlsTip _controlsTip = null!;
    // Заход, для которого подсказка управления уже считала показ; только сравнивается по ссылке.
    private RunController? _tipRun;

    /// <summary>Подсказка управления: галочка «Подсказки управления» и обновление клавиш после настроек.</summary>
    public ControlsTip ControlsTip => _controlsTip;

    private Control _intermissionPanel = null!;
    private Label _intermissionLabel = null!;
    private Button _nextWaveButton = null!;

    private Control _outcomePanel = null!;
    private Label _deathTitle = null!;
    private Label _defeatTitle = null!;
    private Label _victoryTitle = null!;
    private Label _outcomeWaveLabel = null!;
    private Button _restartButton = null!;
    private Button _campButton = null!;

    // Шаблоны надписей с числами. Сами тексты лежат в .tscn (например «Волна {0} / {1}»),
    // код только подставляет числа: string.Format здесь — как snprintf по строке формата из ресурса.
    private string _waveFormat = "";
    private string _enemiesFormat = "";
    private string _intermissionFormat = "";
    private string _outcomeWaveFormat = "";
    private string _tierFormat = "";

    // Модели, на чьи сигналы HUD подписан прямо сейчас. Отдельно от _health и _run: после выхода из дерева
    // подписок нет, а _health и _run помнят, к чему привязаться при возвращении.
    private HealthComponent? _boundHealth;
    private RunController? _boundRun;

    private Outcome _outcome = Outcome.None;

    // ---------- Комнаты (шаг 14): поля заготовки ----------

    /// <summary>Строка номера комнаты бесконечного режима вместо «Волна N / M»: {0} — номер комнаты.</summary>
    [Export] private string _roomFormat = "Комната {0}";

    /// <summary>Строка исхода бесконечного режима: {0} — пройдено комнат, {1} — рекорд.</summary>
    [Export] private string _roomsOutcomeFormat = "Пройдено комнат: {0}, рекорд: {1}";

    // Поток комнат захода; null — заход на арене или поток не подключён.
    private RoomFlowController? _roomFlow;
    // Рекорд бесконечного режима на начало захода (SetupRecord).
    private int _endlessRecord;
    // Пройдено комнат бесконечного захода по сигналам самого захода — на случай, когда поток не подключён (SetupRooms).
    // Определение то же, что у RoomFlowController.RoomsCleared: номер последней зачищенной волны (волна N — комната N).
    private int _runRoomsCleared;

    // ---------- Добыча (шаг 9): поля ----------
    [Export] private LootController? _loot;
    private LootController? _boundLoot;
    private GoldCounter _goldCounter = null!;
    private LootToast _lootToast = null!;
    private BuffIcons _buffIcons = null!;

    /// <summary>Подключает здоровье героя из кода. Можно вызывать и до добавления в дерево, и после.</summary>
    public void Setup(HealthComponent health)
    {
        _health = health;

        // До _Ready узлы %HealthBar и прочие ещё не найдены, поэтому только запоминаем компонент:
        // _Ready привяжет его сам. После _Ready привязываем сразу.
        if (IsNodeReady())
            BindHealth(health);
    }

    /// <summary>
    /// Шаг 14 (заготовка): подключает поток комнат захода. Сейчас HUD берёт у него только число пройденных комнат для
    /// панели исхода; подсказка «Двери открыты», стрелки к выходам и затемнение — работа линии HUD комнат.
    /// Можно вызывать до добавления в дерево и после.
    /// </summary>
    public void SetupRooms(RoomFlowController flow)
    {
        _roomFlow = flow;
    }

    /// <summary>
    /// Шаг 14 (заготовка): рекорд бесконечного режима на начало захода (HeroProfile.EndlessBest). Панель исхода
    /// показывает наибольшее из него и числа пройденных комнат этого захода.
    /// </summary>
    public void SetupRecord(int best)
    {
        _endlessRecord = best;
    }

    /// <summary>
    /// Подключает заход из кода. Можно вызывать и до добавления в дерево, и после, в любом состоянии захода:
    /// HUD сам прочитает текущее состояние. Удобнее всего — до StartRun(), тогда HUD получит и первые сигналы.
    /// </summary>
    // Не перегрузка Setup: Godot регистрирует для вызовов из GDScript и через Call только одну перегрузку
    // с данным именем, вторая оттуда недоступна. Поэтому у метода своё имя.
    public void SetupRun(RunController run)
    {
        _run = run;

        if (IsNodeReady())
            BindRun(run);
    }

    /// <summary>
    /// Подключает щит героя к полоске щита. Можно вызывать и до добавления в дерево, и после.
    /// Без щита полоска скрыта.
    /// </summary>
    public void SetupShield(Shield shield)
    {
        _shield = shield;
        if (IsNodeReady())
            _shieldBar.Setup(shield);
    }

    /// <summary>
    /// Подключает перекат героя к полоске перезарядки. Можно вызывать и до добавления в дерево, и после.
    /// Пока перекат не приём класса, полоска скрыта.
    /// </summary>
    public void SetupDodgeRoll(DodgeRoll roll)
    {
        _dodgeRoll = roll;
        if (IsNodeReady())
            _dodgeRollBar.Setup(roll);
    }

    /// <summary>
    /// Подключает барьер героя к его полоске. Можно вызывать и до добавления в дерево, и после.
    /// Пока барьер не приём класса, полоска скрыта.
    /// </summary>
    public void SetupBarrier(Barrier barrier)
    {
        _barrier = barrier;
        if (IsNodeReady())
            _barrierBar.Setup(barrier);
    }

    /// <summary>
    /// Подключает героя к строке слотов оружия (что в руках и что в запасе) и к счётчику дополнительных жизней.
    /// Можно вызывать и до добавления в дерево, и после. Без героя строка и счётчик скрыты.
    /// </summary>
    public void SetupWeapons(Hero hero)
    {
        _weaponsOwner = hero;
        if (IsNodeReady())
        {
            _weaponSlotsBar.Setup(hero);
            _extraLives.Setup(hero);
            _hitFeedback.SetupHero(hero);
            _controlsTip.Setup(hero);
        }
    }

    /// <summary>
    /// Показывает или прячет кнопку «В лагерь» на панели исхода. Включает тот, кто слушает
    /// <see cref="CampRequestedEventHandler">CampRequested</see>. Можно вызывать до добавления в дерево и после.
    /// </summary>
    public void SetCampAvailable(bool available)
    {
        _campAvailable = available;
        if (IsNodeReady())
            _campButton.Visible = available;
    }

    /// <summary>Подключает ману героя к полоске маны. Можно вызывать и до добавления в дерево, и после.</summary>
    public void SetupMana(ManaComponent mana)
    {
        _mana = mana;
        if (IsNodeReady())
            _manaBar.Setup(mana);
    }

    /// <summary>
    /// Подключает способности захода к значкам Q/E. Можно вызывать и до добавления в дерево, и после.
    /// Экран выбора подключается вместе с заходом (SetupRun): его модель — RunController.
    /// </summary>
    public void SetupAbilities(RunAbilitiesController abilities)
    {
        _abilities = abilities;
        if (IsNodeReady())
            _abilitySlotsBar.Setup(abilities);
    }

    public override void _Ready()
    {
        // % — поиск по уникальному имени внутри этой сцены, не зависит от того, где узел лежит в дереве.
        _healthBar = GetNode<ProgressBar>("%HealthBar");
        _healthLabel = GetNode<Label>("%HealthLabel");

        _waveCounter = GetNode<Control>("%WaveCounter");
        _waveLabel = GetNode<Label>("%WaveLabel");
        _enemiesLabel = GetNode<Label>("%EnemiesLabel");
        _tierLabel = GetNode<Label>("%TierLabel");

        _arrows = GetNode<OffscreenArrows>("%OffscreenArrows");
        _shieldBar = GetNode<ShieldBar>("%ShieldBar");
        if (_shield != null)
            _shieldBar.Setup(_shield);
        _dodgeRollBar = GetNode<DodgeRollBar>("%DodgeRollBar");
        if (_dodgeRoll != null)
            _dodgeRollBar.Setup(_dodgeRoll);
        _barrierBar = GetNode<BarrierBar>("%BarrierBar");
        if (_barrier != null)
            _barrierBar.Setup(_barrier);
        _weaponSlotsBar = GetNode<WeaponSlotsBar>("%WeaponSlotsBar");
        // Шаг 8: счётчик жизней сам слушает героя и сам отписывается, как строка слотов.
        _extraLives = GetNode<ExtraLivesCounter>("%ExtraLivesCounter");
        _hitFeedback = GetNode<HitFeedback>("%HitFeedback");
        _enemyHealthBars = GetNode<EnemyHealthBars>("%EnemyHealthBars");
        _controlsTip = GetNode<ControlsTip>("%ControlsTip");
        if (_weaponsOwner != null)
        {
            _weaponSlotsBar.Setup(_weaponsOwner);
            _extraLives.Setup(_weaponsOwner);
            _hitFeedback.SetupHero(_weaponsOwner);
            _controlsTip.Setup(_weaponsOwner);
        }

        _manaBar = GetNode<ManaBar>("%ManaBar");
        if (_mana != null)
            _manaBar.Setup(_mana);
        _abilitySlotsBar = GetNode<AbilitySlotsBar>("%AbilitySlotsBar");
        if (_abilities != null)
            _abilitySlotsBar.Setup(_abilities);
        _abilityChoiceScreen = GetNode<AbilityChoiceScreen>("%AbilityChoiceScreen");
        _bossHealthBar = GetNode<BossHealthBar>("%BossHealthBar");

        _intermissionPanel = GetNode<Control>("%IntermissionPanel");
        _intermissionLabel = GetNode<Label>("%IntermissionLabel");
        _nextWaveButton = GetNode<Button>("%NextWaveButton");

        _outcomePanel = GetNode<Control>("%OutcomePanel");
        _deathTitle = GetNode<Label>("%DeathTitle");
        _defeatTitle = GetNode<Label>("%DefeatTitle");
        _victoryTitle = GetNode<Label>("%VictoryTitle");
        _outcomeWaveLabel = GetNode<Label>("%OutcomeWaveLabel");
        _restartButton = GetNode<Button>("%RestartButton");
        _campButton = GetNode<Button>("%CampButton");
        _campButton.Visible = _campAvailable;

        _goldCounter = GetNode<GoldCounter>("%GoldCounter");
        _lootToast = GetNode<LootToast>("%LootToast");
        _buffIcons = GetNode<BuffIcons>("%BuffIcons");

        _waveFormat = _waveLabel.Text;
        _enemiesFormat = _enemiesLabel.Text;
        _intermissionFormat = _intermissionLabel.Text;
        _outcomeWaveFormat = _outcomeWaveLabel.Text;
        _tierFormat = _tierLabel.Text;

        // Начальная картинка без моделей: заход не подключён, панели скрыты.
        _waveCounter.Visible = false;
        _intermissionPanel.Visible = false;
        _outcomePanel.Visible = false;

        // += на сигнале — подписка, -= — отписка: как добавить/убрать функцию в списке std::function.
        // Кнопки — дочерние узлы HUD и живут столько же, поэтому от них не отписываемся.
        _restartButton.Pressed += OnRestartPressed;
        _campButton.Pressed += EmitSignalCampRequested;
        _nextWaveButton.Pressed += OnNextWavePressed;

        BindModels();
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево (узел вынули и вставили обратно): _Ready второй раз не вызывается,
        // а подписки сняты в _ExitTree — восстанавливаем их. При первом входе узел ещё не готов, тут ничего.
        if (IsNodeReady())
            BindModels();
    }

    public override void _ExitTree()
    {
        UnbindRun();
        UnbindHealth();
        UnbindLoot();
        UnbindProgress();
    }

    public override void _Process(double delta)
    {
        // Стрелки пересчитываются каждый кадр: враги и камера двигаются, а ссылки на врагов между кадрами
        // хранить нельзя (контракт AliveEnemies). Список отдаётся виджету только на время вызова.
        if (_boundRun != null && IsInstanceValid(_boundRun) && _boundRun.State == RunState.WaveInProgress)
            _arrows.ShowTargets(_boundRun.AliveEnemies, GetViewport().GetCamera3D());
        else
            _arrows.Clear();

        // Секунды усилений — из модели: виджет своего отсчёта не ведёт, поэтому на паузе дерева число стоит
        // вместе с таймером LootController (HUD работает и на паузе, а таймер идёт в кадрах физики).
        if (_boundLoot != null && IsInstanceValid(_boundLoot))
        {
            foreach (int kind in _buffIcons.ShownKinds)
                _buffIcons.SetTimeLeft(kind, _boundLoot.BuffTimeLeft(kind));
        }
    }

    // Заход раньше здоровья: если заход подключён и идёт, смерть героя панель «Вы погибли» уже не откроет.
    private void BindModels()
    {
        if (_run != null)
            BindRun(_run);
        if (_health != null)
            BindHealth(_health);
        if (_loot != null)
            BindLoot(_loot);
        if (_heroLevel != null)
            BindProgress(_heroLevel);
    }

    // ---------- Здоровье ----------

    private void BindHealth(HealthComponent health)
    {
        UnbindHealth();

        _boundHealth = health;
        _boundHealth.HealthChanged += OnHealthChanged;
        _boundHealth.Died += OnHealthDied;

        // Начальное значение читаем сами: в _Ready компонент сигнал не шлёт, а Current верен в любой момент.
        OnHealthChanged(health.Current, health.MaxHealth);
        if (health.IsDead)
            OnHealthDied();
    }

    private void UnbindHealth()
    {
        // Компонент мог быть уже удалён раньше HUD (IsInstanceValid — как проверка висячего указателя,
        // которой в C++ нет). У удалённого объекта отписываться не от чего.
        if (_boundHealth != null && IsInstanceValid(_boundHealth))
        {
            _boundHealth.HealthChanged -= OnHealthChanged;
            _boundHealth.Died -= OnHealthDied;
        }

        _boundHealth = null;
    }

    private void OnHealthChanged(float current, float max)
    {
        _healthBar.MaxValue = max;
        _healthBar.Value = current;

        // Обычное округление: погрешность float (99,0000153 после десяти ударов по 0,1) не должна давать лишнюю единицу.
        // Но живой герой (0,4 HP) не видит 0: для current > 0 показываем не меньше 1.
        int shown = Mathf.RoundToInt(current);
        if (current > 0f && shown < 1)
            shown = 1;
        _healthLabel.Text = $"{shown} / {Mathf.RoundToInt(max)}";

        // Здоровье вернули (Restore) — герой снова жив, панель «Вы погибли» не нужна.
        // Поражение и победу так не закрыть: их решает заход, и они конечные.
        if (current > 0f && _outcome == Outcome.Death)
            HideOutcome();
    }

    private void OnHealthDied()
    {
        // С идущим заходом исход решает только он (RunLost). «Вы погибли» показываем, как на шаге 2,
        // если захода нет, он уже удалён или не начался (StartRun не прошёл проверку данных):
        // иначе игрок остался бы без кнопки перезапуска.
        if (RunDecidesOutcome())
            return;

        ShowOutcome(Outcome.Death, 0, 0);
    }

    private bool RunDecidesOutcome()
    {
        return _boundRun != null && IsInstanceValid(_boundRun) && _boundRun.State != RunState.NotStarted;
    }

    // ---------- Заход ----------

    private void BindRun(RunController run)
    {
        UnbindRun();

        // Подсказка управления показывает отсчёт волны 1 один раз за заход: сбрасывается только для другого захода,
        // а не при повторном подключении того же (выход из дерева и возврат).
        if (run != _tipRun)
        {
            _tipRun = run;
            _controlsTip.ResetForNewRun();
        }

        _boundRun = run;
        // Рисуют IntermissionStarted и RunWon (они всегда приходят за WaveCleared); WaveCleared нужен только для счёта
        // пройденных комнат бесконечного захода.
        _runRoomsCleared = RoomsClearedByState(run);
        _boundRun.WaveCleared += OnWaveClearedCount;
        _boundRun.WaveStarted += OnWaveStarted;
        _boundRun.EnemiesRemainingChanged += OnEnemiesRemainingChanged;
        _boundRun.IntermissionStarted += OnIntermissionStarted;
        _boundRun.RunWon += OnRunWon;
        _boundRun.RunLost += OnRunLost;
        _boundRun.AbilityChoicesFinished += OnAbilityChoicesFinished;
        _boundRun.EnemySpawned += OnEnemySpawned;
        _abilityChoiceScreen.Setup(run);
        // Ступень за заход не меняется: подпись ставится один раз при подключении.
        _tierLabel.Text = string.Format(_tierFormat, run.Tier);
        // Шаг 14: у бесконечного режима ступень меняется с глубиной; подписи ступени пока нет.
        _tierLabel.Visible = !run.IsEndless;

        // Прежний исход больше не действует: панель «Вы погибли» принадлежит режиму без захода,
        // а исход этого захода (если он уже есть) ShowRunState покажет заново.
        if (_outcome != Outcome.None)
            HideOutcome();

        ShowRunState(run);

        // Заход не начат, а герой уже мёртв: исход заход не решит, показываем «Вы погибли».
        if (_boundHealth != null && IsInstanceValid(_boundHealth) && _boundHealth.IsDead)
            OnHealthDied();
    }

    private void UnbindRun()
    {
        if (_boundRun != null && IsInstanceValid(_boundRun))
        {
            _boundRun.WaveCleared -= OnWaveClearedCount;
            _boundRun.WaveStarted -= OnWaveStarted;
            _boundRun.EnemiesRemainingChanged -= OnEnemiesRemainingChanged;
            _boundRun.IntermissionStarted -= OnIntermissionStarted;
            _boundRun.RunWon -= OnRunWon;
            _boundRun.RunLost -= OnRunLost;
            _boundRun.AbilityChoicesFinished -= OnAbilityChoicesFinished;
            _boundRun.EnemySpawned -= OnEnemySpawned;
        }

        _boundRun = null;
    }

    private void OnWaveClearedCount(int wave, int totalWaves) => _runRoomsCleared = wave;

    // Последняя зачищенная волна по состоянию захода: для подключения посреди захода, до первого WaveCleared.
    // В перерыве CurrentWave — пройденная, во время волны — идущая. После поражения CurrentWave — волна гибели:
    // она зачищена, только если герой погиб в перерыве (тогда EnemiesRemaining == 0). Враги, умершие уже после
    // поражения, могут довести EnemiesRemaining до нуля без зачистки: при подключении после такого исхода число
    // выйдет на единицу больше. HUD, подписанный с начала захода, считает по WaveCleared и этой ошибки не делает.
    private static int RoomsClearedByState(RunController run) => run.State switch
    {
        RunState.Intermission or RunState.Won => run.CurrentWave,
        RunState.WaveInProgress => run.CurrentWave - 1,
        RunState.Lost => run.EnemiesRemaining == 0 ? run.CurrentWave : run.CurrentWave - 1,
        _ => 0,
    };

    // Рисует заход по его свойствам: подключение после StartRun(), в перерыве или после исхода даёт ту же картинку,
    // что и сигналы. switch по enum — как в C++.
    private void ShowRunState(RunController run)
    {
        switch (run.State)
        {
            case RunState.NotStarted:
                _waveCounter.Visible = false;
                _intermissionPanel.Visible = false;
                _controlsTip.HideTip();
                break;
            case RunState.WaveInProgress:
                OnWaveStarted(run.CurrentWave, run.TotalWaves);
                OnEnemiesRemainingChanged(run.EnemiesRemaining, run.EnemiesTotal);
                // Подключение посреди волны: босс мог появиться раньше.
                foreach (Node3D enemy in run.AliveEnemies)
                {
                    if (enemy is Enemy e)
                        OnEnemySpawned(e);
                }
                break;
            case RunState.Intermission:
                OnIntermissionStarted(run.CurrentWave + 1, run.TotalWaves);
                break;
            case RunState.Won:
                OnRunWon();
                break;
            case RunState.Lost:
                OnRunLost();
                break;
        }
    }

    private void OnWaveStarted(int wave, int totalWaves)
    {
        _intermissionPanel.Visible = false;

        // Подсказка управления: ещё несколько секунд волны 1, с волны 2 её нет.
        if (wave == 1)
            _controlsTip.StartCountdown();
        else
            _controlsTip.HideTip();

        _waveCounter.Visible = true;
        ShowWaveLine(wave, totalWaves);
        // Счётчик врагов придёт следом сигналом EnemiesRemainingChanged; до него берём из свойств.
        _enemiesLabel.Visible = true;
        if (_boundRun != null)
            SetEnemiesText(_boundRun.EnemiesRemaining, _boundRun.EnemiesTotal);
    }

    // Шаг 7: появился враг волны. Босс (EnemyDef.IsBoss) получает свою полоску с именем из EnemyDef.DisplayName.
    // `x is { P: true }` — «не null и P == true», как `x && x->P` в C++.
    private void OnEnemySpawned(Enemy enemy)
    {
        _hitFeedback.TrackEnemy(enemy);
        _enemyHealthBars.TrackEnemy(enemy);
        if (enemy.Def is { IsBoss: true } def)
            _bossHealthBar.Setup(enemy.Health, def.DisplayName);
    }

    private void OnEnemiesRemainingChanged(int remaining, int total)
    {
        // Приходит и после поражения: текст обновляем, а видимость решают старт волны и перерыв.
        SetEnemiesText(remaining, total);
    }

    private void OnIntermissionStarted(int nextWave, int totalWaves)
    {
        // Сам по себе открывает перерыв: не рассчитываем, что перед ним был WaveCleared
        // (на шаге 8 перерыв сможет открыться и перед волной 1).
        _waveCounter.Visible = true;
        ShowWaveLine(nextWave - 1, totalWaves);
        _enemiesLabel.Visible = false;

        _intermissionLabel.Text = string.Format(_intermissionFormat, nextWave, totalWaves);

        // Перерыв перед волной 1 — начало захода (выбор первой способности и «Дальше»): подсказка управления видна.
        if (nextWave == 1)
            _controlsTip.ShowBeforeFirstWave();
        else
            _controlsTip.HideTip();

        // Пока идёт выбор способности, «Дальше» не показываем: панель откроет AbilityChoicesFinished.
        // Шаг 14: при потоке комнат «Дальше» нет совсем — волну начинает вход героя в дверь.
        if (_boundRun != null && (_boundRun.IsChoosingAbility || _boundRun.WavesStartedByRoomFlow))
        {
            _intermissionPanel.Visible = false;
            return;
        }
        _intermissionPanel.Visible = true;

        // Кнопка в фокусе сама нажимается на ui_accept (Enter, Space): своего действия ввода не нужно.
        Focus(_nextWaveButton);
    }

    private void OnAbilityChoicesFinished()
    {
        if (_boundRun != null && _boundRun.State == RunState.Intermission)
            OnIntermissionStarted(_boundRun.CurrentWave + 1, _boundRun.TotalWaves);
    }

    private void OnRunWon()
    {
        if (_boundRun != null)
            ShowOutcome(Outcome.Victory, _boundRun.CurrentWave, _boundRun.TotalWaves);
    }

    private void OnRunLost()
    {
        if (_boundRun != null)
            ShowOutcome(Outcome.Defeat, _boundRun.CurrentWave, _boundRun.TotalWaves);
    }

    // Строка волны; до первой волны (перерыв перед волной 1) прячется.
    private void ShowWaveLine(int wave, int totalWaves)
    {
        _waveLabel.Visible = wave >= 1;
        _waveLabel.Text = _boundRun is { IsEndless: true }
            ? string.Format(_roomFormat, wave)
            : string.Format(_waveFormat, wave, totalWaves);
    }

    private void SetEnemiesText(int remaining, int total)
    {
        _enemiesLabel.Text = string.Format(_enemiesFormat, remaining, total);
    }

    // ---------- Исход ----------

    // Одна панель на все исходы: видна ровно одна надпись-заголовок, две панели сразу невозможны.
    private void ShowOutcome(Outcome outcome, int wave, int totalWaves)
    {
        _outcome = outcome;

        _intermissionPanel.Visible = false;
        _arrows.Clear();
        _controlsTip.HideTip();

        _deathTitle.Visible = outcome == Outcome.Death;
        _defeatTitle.Visible = outcome == Outcome.Defeat;
        _victoryTitle.Visible = outcome == Outcome.Victory;

        // Номер волны есть только у исхода захода.
        _outcomeWaveLabel.Visible = outcome != Outcome.Death;
        _outcomeWaveLabel.Text = string.Format(_outcomeWaveFormat, wave, totalWaves);
        if (_boundRun is { IsEndless: true })
        {
            int cleared = _roomFlow != null && IsInstanceValid(_roomFlow) ? _roomFlow.RoomsCleared : _runRoomsCleared;
            _outcomeWaveLabel.Text = string.Format(_roomsOutcomeFormat, cleared, Mathf.Max(cleared, _endlessRecord));
        }

        _outcomePanel.Visible = true;
        Focus(_restartButton);
    }

    private void HideOutcome()
    {
        _outcome = Outcome.None;
        _outcomePanel.Visible = false;
    }

    // ---------- Добыча (шаг 9) ----------

    /// <summary>
    /// Подключает добычу захода: золото, сообщения о подборе и значки усилений. Можно вызывать и до добавления
    /// в дерево, и после. Виджеты только показывают, подписан на добычу презентер (этот класс).
    /// </summary>
    public void SetupLoot(LootController loot)
    {
        _loot = loot;
        if (IsNodeReady())
            BindLoot(loot);
    }

    private void BindLoot(LootController loot)
    {
        UnbindLoot();

        _boundLoot = loot;
        _boundLoot.GoldChanged += _goldCounter.ShowGold;
        _boundLoot.ItemPicked += _lootToast.ShowItem;
        _boundLoot.BackpackFull += _lootToast.ShowBackpackFull;
        _boundLoot.BuffStarted += _buffIcons.ShowBuff;
        _boundLoot.BuffEnded += _buffIcons.HideBuff;

        // Начальное число читаем сами: Setup добычи мог прислать GoldChanged до подключения.
        _goldCounter.ShowGold(loot.GoldCollected);
    }

    private void UnbindLoot()
    {
        // Контроллер добычи живёт рядом с HUD, а не внутри: мог быть удалён раньше.
        if (_boundLoot != null && IsInstanceValid(_boundLoot))
        {
            _boundLoot.GoldChanged -= _goldCounter.ShowGold;
            _boundLoot.ItemPicked -= _lootToast.ShowItem;
            _boundLoot.BackpackFull -= _lootToast.ShowBackpackFull;
            _boundLoot.BuffStarted -= _buffIcons.ShowBuff;
            _boundLoot.BuffEnded -= _buffIcons.HideBuff;
        }

        _boundLoot = null;
    }

    // ---------- Уровень героя ----------

    // Уровень героя — объект Core из профиля, живёт в автозагрузке дольше HUD: отписка в _ExitTree обязательна.
    private HeroLevel? _heroLevel;
    private HeroLevel? _boundHeroLevel;
    // Уровень на момент прошлого сообщения: одно начисление может дать несколько уровней, очки считаются за все.
    private int _shownLevel;

    /// <summary>
    /// Подключает уровень героя: на каждый новый уровень сообщение «Новый уровень N: +K очков».
    /// Можно вызывать и до добавления в дерево, и после.
    /// </summary>
    public void SetupProgress(HeroLevel heroLevel)
    {
        _heroLevel = heroLevel;
        if (IsNodeReady())
            BindProgress(heroLevel);
    }

    private void BindProgress(HeroLevel heroLevel)
    {
        UnbindProgress();
        _boundHeroLevel = heroLevel;
        _shownLevel = heroLevel.Level;
        // Событие C# (event Action<int>), а не сигнал Godot: подписка тем же +=, только источник — обычный объект.
        _boundHeroLevel.LeveledUp += OnLeveledUp;
    }

    private void UnbindProgress()
    {
        if (_boundHeroLevel != null)
            _boundHeroLevel.LeveledUp -= OnLeveledUp;
        _boundHeroLevel = null;
    }

    private void OnLeveledUp(int level)
    {
        int points = (level - _shownLevel) * _boundHeroLevel!.Rules.PointsPerLevel;
        _shownLevel = level;
        _lootToast.ShowLevelUp(level, points);
    }

    // ---------- Кнопки ----------

    private static void Focus(Button button)
    {
        // При повторном входе в дерево _EnterTree корня вызывается раньше, чем дети входят в дерево,
        // а фокус можно дать только узлу в дереве. Тогда откладываем до конца кадра.
        if (button.IsInsideTree())
            button.GrabFocus();
        else
            button.CallDeferred(Control.MethodName.GrabFocus);
    }

    private void OnNextWavePressed()
    {
        // Двойное нажатие безопасно: вне перерыва StartNextWave ничего не делает.
        // Панель прячет сигнал WaveStarted, а не сама кнопка: если волна не началась, панель остаётся.
        if (_boundRun != null && IsInstanceValid(_boundRun))
            _boundRun.StartNextWave();
    }

    private void OnRestartPressed()
    {
        // EmitSignal... — метод, который генератор кода Godot создал по делегату RestartRequestedEventHandler.
        EmitSignalRestartRequested();
    }
}
