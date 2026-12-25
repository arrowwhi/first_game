using Game.Abilities;
using Game.Core.Combat;
using Game.Core.Progression;
using Game.Enemies;
using Game.Items;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Run;

/// <summary>
/// Слушатель боя захода для звука (шаг 12): подписывается на сигналы захода, героя, его щита, добычи, способностей
/// и событий боя и просит звук у <see cref="ISoundSink"/>. Сам ничего не решает и ничего не меняет: только переводит
/// событие в Id звука (<see cref="SoundIds"/>) и место.
/// <para>
/// Зависимости приходят в <see cref="Setup"/> от корня захода (<c>Main</c>): автозагрузку звука фича видеть не может
/// (CLAUDE.md, правило 6 зависимостей), поэтому получает её интерфейсом. Узел лежит в <c>app/main.tscn</c>.
/// </para>
/// <para>
/// Звуки мира (удары, выстрелы, смерти, подбор) звучат в месте события через <see cref="ISoundSink.PlayAt"/> и на паузе
/// стоят вместе с миром. Ход захода (волна, победа, поражение, выбор способности, новый уровень) — звуки интерфейса
/// (<see cref="ISoundSink.Play"/>).
/// </para>
/// <para>
/// Шаг 14: в бесконечном режиме слушает и поток комнат (<see cref="RoomFlowController"/>): шаг в дверь (начало
/// перехода, <see cref="RoomFlowController.FadeRequested"/> в черноту), новая комната (<see cref="RoomFlowController.RoomEntered"/>)
/// и открытые выходы (<see cref="RoomFlowController.ExitsOpened"/>). Звук выходов идёт с задержкой
/// <see cref="_exitsOpenedSoundDelay"/>: без выбора способности выходы открываются в кадре зачистки, с выбором — в кадре
/// выбора, и без задержки он лёг бы на звук зачистки или выбора.
/// </para>
/// </summary>
public partial class RunSounds : Node
{
    /// <summary>
    /// Через сколько секунд после открытия выходов звучат двери. Звук зачистки (0,95 с) к 0,6 с тише своего пика
    /// на 12 дБ, звук выбора способности (0,55 с) уже кончился. На паузе отсчёт стоит.
    /// </summary>
    [Export] private float _exitsOpenedSoundDelay = 0.6f;

    private RunController? _run;
    private RoomFlowController? _rooms;
    private LootController? _loot;
    private Hero? _hero;
    private HeroLevel? _heroLevel;
    private ISoundSink? _sink;

    // На что подписан узел сейчас: после выхода из дерева подписок нет, а поля выше помнят, к чему вернуться.
    private bool _bound;
    private RunCombatEvents? _boundEvents;
    private RunAbilitiesController? _boundAbilities;
    private Shield? _boundShield;
    private HurtboxComponent? _boundHeroHurtbox;
    private RoomFlowController? _boundRooms;

    // Сколько секунд осталось до звука открытых выходов; меньше нуля — звук не ждёт.
    private double _doorsOpenIn = -1;

    // Золото, о котором уже прозвучала монета: GoldChanged приходит и при Setup добычи (с нулём), без подбора.
    private int _lastGold;

    /// <summary>Подключён ли слушатель (Setup вызван).</summary>
    public bool IsSetUp => _sink != null;

    /// <summary>
    /// Подключает слушатель к заходу. Звать до <see cref="RunController.StartRun"/>: первые сигналы волны 1 приходят
    /// внутри него. Повторный вызов отключает прежние модели. <paramref name="rooms"/> — поток комнат бесконечного
    /// режима; на арене, где комнат нет, null.
    /// </summary>
    public void Setup(RunController run, RoomFlowController? rooms, LootController loot, Hero hero, HeroLevel heroLevel,
        ISoundSink sink)
    {
        Unbind();
        _run = run;
        _rooms = rooms;
        _loot = loot;
        _hero = hero;
        _heroLevel = heroLevel;
        _sink = sink;
        if (IsInsideTree())
            Bind();
    }

    public override void _Ready()
    {
        // Отсчёт до звука дверей включает _Process только на время ожидания.
        SetProcess(false);
    }

    public override void _Process(double delta)
    {
        if (_doorsOpenIn < 0)
        {
            SetProcess(false);
            return;
        }
        _doorsOpenIn -= delta;
        if (_doorsOpenIn > 0)
            return;
        CancelDoorsOpen();
        if (_bound)
            _sink?.Play(SoundIds.DoorsOpen);
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: подписки сняты в _ExitTree, возвращаем их.
        if (_sink != null)
            Bind();
    }

    public override void _ExitTree()
    {
        Unbind();
    }

    // ---------- Подписки ----------

    private void Bind()
    {
        if (_bound || _run == null || _loot == null || _hero == null || _heroLevel == null)
            return;
        _bound = true;

        _run.WaveStarted += OnWaveStarted;
        _run.WaveCleared += OnWaveCleared;
        _run.RunWon += OnRunWon;
        _run.RunLost += OnRunLost;
        _run.EnemySpawned += OnEnemySpawned;

        // События боя — объект C# захода, а не узел: += на event (как добавить std::function в список).
        _boundEvents = _run.CombatEvents;
        _boundEvents.ShotFired += OnShotFired;
        _boundEvents.StrikePlaced += OnStrikePlaced;
        _boundEvents.WeaponHit += OnWeaponHit;
        _boundEvents.Blocked += OnBlocked;
        _boundEvents.EnemyKilled += OnEnemyKilled;
        _boundEvents.DodgeStarted += OnDodgeStarted;
        _boundEvents.BarrierRaised += OnBarrierRaised;
        _boundEvents.BarrierAbsorbed += OnBarrierAbsorbed;
        _boundEvents.BarrierBroken += OnBarrierBroken;

        _boundAbilities = _run.Abilities;
        if (_boundAbilities != null)
        {
            _boundAbilities.AbilityTaken += OnAbilityTaken;
            _boundAbilities.ActiveUsed += OnActiveUsed;
        }

        _hero.Died += OnHeroDied;
        _hero.Revived += OnHeroRevived;
        _boundShield = _hero.Shield;
        _boundShield.BrokenChanged += OnShieldBrokenChanged;
        // Зона урона героя — его прямой ребёнок (так же её находит отклик на попадание).
        _boundHeroHurtbox = FirstChildOfType<HurtboxComponent>(_hero);
        if (_boundHeroHurtbox != null)
            _boundHeroHurtbox.HitResolved += OnHeroHitResolved;

        _lastGold = _loot.GoldCollected;
        _loot.GoldChanged += OnGoldChanged;
        _loot.HealthPotionPicked += OnPotionPicked;
        _loot.ManaPotionPicked += OnPotionPicked;
        _loot.BuffStarted += OnBuffStarted;
        _loot.ItemPicked += OnItemPicked;

        // Уровень героя — объект Core профиля, живёт в автозагрузке дольше захода: отписка в Unbind обязательна.
        _heroLevel.LeveledUp += OnLeveledUp;

        // Поток комнат есть только в бесконечном режиме.
        if (_rooms != null && IsInstanceValid(_rooms))
        {
            _boundRooms = _rooms;
            _boundRooms.ExitsOpened += OnExitsOpened;
            _boundRooms.FadeRequested += OnRoomFadeRequested;
            _boundRooms.RoomEntered += OnRoomEntered;
        }

        // Подключение посреди волны: враги, появившиеся раньше, тоже получают звук рывка.
        foreach (Node3D enemy in _run.AliveEnemies)
        {
            if (enemy is Enemy e)
                OnEnemySpawned(e);
        }
    }

    private void Unbind()
    {
        if (!_bound)
            return;
        _bound = false;

        // Узлы могли быть удалены раньше слушателя (IsInstanceValid — проверка висячего указателя, которой в C++ нет).
        if (_run != null && IsInstanceValid(_run))
        {
            _run.WaveStarted -= OnWaveStarted;
            _run.WaveCleared -= OnWaveCleared;
            _run.RunWon -= OnRunWon;
            _run.RunLost -= OnRunLost;
            _run.EnemySpawned -= OnEnemySpawned;
        }
        if (_boundEvents != null)
        {
            _boundEvents.ShotFired -= OnShotFired;
            _boundEvents.StrikePlaced -= OnStrikePlaced;
            _boundEvents.WeaponHit -= OnWeaponHit;
            _boundEvents.Blocked -= OnBlocked;
            _boundEvents.EnemyKilled -= OnEnemyKilled;
            _boundEvents.DodgeStarted -= OnDodgeStarted;
            _boundEvents.BarrierRaised -= OnBarrierRaised;
            _boundEvents.BarrierAbsorbed -= OnBarrierAbsorbed;
            _boundEvents.BarrierBroken -= OnBarrierBroken;
        }
        if (_boundAbilities != null && IsInstanceValid(_boundAbilities))
        {
            _boundAbilities.AbilityTaken -= OnAbilityTaken;
            _boundAbilities.ActiveUsed -= OnActiveUsed;
        }
        if (_hero != null && IsInstanceValid(_hero))
        {
            _hero.Died -= OnHeroDied;
            _hero.Revived -= OnHeroRevived;
        }
        if (_boundShield != null && IsInstanceValid(_boundShield))
            _boundShield.BrokenChanged -= OnShieldBrokenChanged;
        if (_boundHeroHurtbox != null && IsInstanceValid(_boundHeroHurtbox))
            _boundHeroHurtbox.HitResolved -= OnHeroHitResolved;
        if (_loot != null && IsInstanceValid(_loot))
        {
            _loot.GoldChanged -= OnGoldChanged;
            _loot.HealthPotionPicked -= OnPotionPicked;
            _loot.ManaPotionPicked -= OnPotionPicked;
            _loot.BuffStarted -= OnBuffStarted;
            _loot.ItemPicked -= OnItemPicked;
        }
        if (_heroLevel != null)
            _heroLevel.LeveledUp -= OnLeveledUp;
        if (_boundRooms != null && IsInstanceValid(_boundRooms))
        {
            _boundRooms.ExitsOpened -= OnExitsOpened;
            _boundRooms.FadeRequested -= OnRoomFadeRequested;
            _boundRooms.RoomEntered -= OnRoomEntered;
        }
        CancelDoorsOpen();

        _boundRooms = null;
        _boundEvents = null;
        _boundAbilities = null;
        _boundShield = null;
        _boundHeroHurtbox = null;
    }

    // Рывок есть у усиленного воина и босса: состояние DashState среди состояний врага. Связь — Callable с методом
    // этого узла: движок рвёт её сам, когда удаляется враг или слушатель. Повторно для того же врага не подключаем.
    private void OnEnemySpawned(Enemy enemy)
    {
        foreach (Node state in enemy.StateMachine.GetChildren())
        {
            if (state is not DashState dash)
                continue;
            var onDash = new Callable(this, MethodName.OnEnemyDashStarted);
            if (!dash.IsConnected(DashState.SignalName.DashStarted, onDash))
                dash.Connect(DashState.SignalName.DashStarted, onDash);
        }
    }

    // ---------- Ход захода ----------

    private void OnWaveStarted(int wave, int totalWaves) => _sink?.Play(SoundIds.WaveStart);

    // Последняя волна звучит победой, а не зачисткой: RunWon приходит следом. В бесконечном режиме (шаг 14) последней
    // волны нет (totalWaves == 0, RunWon не приходит): зачистка звучит на каждой комнате.
    private void OnWaveCleared(int wave, int totalWaves)
    {
        if (_run!.IsEndless || wave < totalWaves)
            _sink?.Play(SoundIds.WaveCleared);
    }

    private void OnRunWon() => _sink?.Play(SoundIds.Victory);

    private void OnRunLost()
    {
        // Выходы могли открыться перед самой смертью: двери после поражения не звучат.
        CancelDoorsOpen();
        _sink?.Play(SoundIds.Defeat);
    }

    private void OnAbilityTaken(string id, int times) => _sink?.Play(SoundIds.AbilityChosen);

    private void OnLeveledUp(int level) => _sink?.Play(SoundIds.LevelUp);

    // ---------- Комнаты (шаг 14) ----------

    // Выходы открылись: звук дверей — через _exitsOpenedSoundDelay, чтобы не лечь на зачистку или выбор способности.
    private void OnExitsOpened()
    {
        _doorsOpenIn = Mathf.Max(_exitsOpenedSoundDelay, 0f);
        SetProcess(true);
    }

    // В черноту поток уводит экран только в кадре входа героя в открытую дверь (RoomFlowController.BeginTransition):
    // это и есть шаг в дверь. RoomLeaving для него поздно: он приходит после затемнения, в одном кадре с RoomEntered.
    // Двери, которые ещё не прозвучали, уже не нужны: герой уходит.
    private void OnRoomFadeRequested(bool toBlack, float seconds)
    {
        if (!toBlack)
            return;
        CancelDoorsOpen();
        _sink?.Play(SoundIds.RoomTransition);
    }

    private void OnRoomEntered(int depth, int entrySide) => _sink?.Play(SoundIds.DoorsClose);

    private void CancelDoorsOpen()
    {
        _doorsOpenIn = -1;
        SetProcess(false);
    }

    // ---------- Бой ----------

    // Тип оружия — из его WeaponDef; без Def считаем ближним боем.
    private static WeaponType TypeOf(Weapon weapon) => weapon.Def?.Type ?? WeaponType.Melee;

    private void OnWeaponHit(Weapon weapon, HurtboxComponent target, float damage, bool isCritical)
    {
        // switch-выражение — как цепочка тернарных операторов в C++, только по значениям enum.
        StringName id = isCritical
            ? SoundIds.HitCritical
            : TypeOf(weapon) switch
            {
                WeaponType.Ranged => SoundIds.ArrowHit,
                WeaponType.Magic => SoundIds.MagicHit,
                _ => SoundIds.Hit,
            };
        PlayAt(id, IsInstanceValid(target) ? target.GlobalPosition : HeroPosition());
    }

    // Выстрел обычной атакой: стрела лука или снаряд посоха. Меч снарядов не выпускает.
    private void OnShotFired(Weapon weapon, Projectile projectile)
    {
        StringName? id = TypeOf(weapon) switch
        {
            WeaponType.Ranged => SoundIds.BowShot,
            WeaponType.Magic => SoundIds.MagicCast,
            _ => null,
        };
        if (id != null)
            PlayAt(id, IsInstanceValid(projectile) ? projectile.GlobalPosition : HeroPosition());
    }

    // Удар по площади поставлен: звук у героя, который его вызвал. Круговой удар воина звучит как способность.
    private void OnStrikePlaced(Weapon weapon, AreaStrike strike) =>
        PlayAt(TypeOf(weapon) == WeaponType.Melee ? SoundIds.AbilityCast : SoundIds.MagicCast, HeroPosition());

    private void OnBlocked(float absorbed, Vector3 sourcePosition, StatsComponent? attacker, WeaponType? weaponType) =>
        PlayAt(SoundIds.ShieldBlock, HeroPosition());

    private void OnShieldBrokenChanged(bool broken)
    {
        if (broken)
            PlayAt(SoundIds.ShieldBreak, HeroPosition());
    }

    // До здоровья дошёл урон: поглощённое щитом звучит блоком (OnBlocked), здесь только прошедшее.
    private void OnHeroHitResolved(float dealt, float absorbed, bool isCritical, Vector3 sourcePosition)
    {
        if (dealt > 0f)
            PlayAt(SoundIds.HeroHurt, HeroPosition());
    }

    // ---------- Приёмы на ПКМ (шаг 13) ----------

    private void OnDodgeStarted(Vector3 position, Vector3 direction) => PlayAt(SoundIds.DodgeRoll, position);

    private void OnBarrierRaised(float capacity) => PlayAt(SoundIds.BarrierRaise, HeroPosition());

    // Удар, который разбил барьер (остаток 0), звучит разбитием (OnBarrierBroken), а не попаданием: один звук на удар.
    private void OnBarrierAbsorbed(float absorbed, float left, Vector3 sourcePosition)
    {
        if (left > 0f)
            PlayAt(SoundIds.BarrierHit, HeroPosition());
    }

    private void OnBarrierBroken() => PlayAt(SoundIds.BarrierBreak, HeroPosition());

    private void OnHeroDied() => PlayAt(SoundIds.HeroDeath, HeroPosition());

    private void OnHeroRevived(int livesLeft) => PlayAt(SoundIds.HeroRevive, HeroPosition());

    private void OnEnemyKilled(string enemyId, Vector3 position) => PlayAt(SoundIds.EnemyDeath, position);

    private void OnEnemyDashStarted(Vector3 position)
    {
        if (_bound)
            PlayAt(SoundIds.EnemyDash, position);
    }

    private void OnActiveUsed(int slot, string id) => PlayAt(SoundIds.AbilityCast, HeroPosition());

    // ---------- Добыча ----------

    private void OnGoldChanged(int total)
    {
        if (total > _lastGold)
            PlayAt(SoundIds.Coin, HeroPosition());
        _lastGold = total;
    }

    private void OnPotionPicked(float fraction) => PlayAt(SoundIds.Potion, HeroPosition());

    private void OnBuffStarted(int kind, float duration) => PlayAt(SoundIds.Buff, HeroPosition());

    private void OnItemPicked(string name, int rarity, bool named, Texture2D? icon) => PlayAt(SoundIds.ItemPickup, HeroPosition());

    // ---------- Помощники ----------

    private void PlayAt(StringName id, Vector3 position) => _sink?.PlayAt(id, position);

    private Vector3 HeroPosition() => _hero != null && IsInstanceValid(_hero) ? _hero.GlobalPosition : Vector3.Zero;

    private static T? FirstChildOfType<T>(Node parent) where T : class
    {
        foreach (Node child in parent.GetChildren())
        {
            if (child is T found)
                return found;
        }
        return null;
    }
}
