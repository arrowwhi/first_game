using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Player;

/// <summary>
/// Герой: бег на WASD, поворот к курсору, атака оружием по ЛКМ, смешивание анимаций по скорости.
/// Здоровье в дочернем HealthComponent; на нуле герой умирает и шлёт Died.
/// Характеристики в дочернем StatsComponent: из них запас здоровья, скорость бега, скорость атаки и урон оружия.
/// Оружие — любой наследник Weapon: герой зовёт TryAttack с прицелом (WeaponAim) и слушает AttackStarted, не зная типа.
/// Два слота оружия: оба создаются из HeroDef.Weapon1/Weapon2 в _Ready и живут дочерними узлами Weapon1 и Weapon2,
/// в руках одно (ActiveSlot), второе выключено. Клавиша swap_weapon (X) меняет их местами, SetWeaponInSlot заменяет оружие.
/// Модель оружия в руке и клип атаки берутся из WeaponDef текущего оружия.
/// Щит (дочерний Shield) поднимается, пока зажата ПКМ, и только если он надет и в руках оружие ближнего боя: с ним
/// герой идёт медленнее и не атакует, а удары спереди перехватывает щит через HurtboxComponent.Guard.
/// Шаг 13: ПКМ — приём класса (<see cref="SetupMove"/>, ресурс <see cref="HeroMoveDef"/>): блок щитом (Shield),
/// перекат (DodgeRoll) или барьер (Barrier). Какой узел работает, решает тип ресурса. Без связки с профилем приём
/// берётся из сцены (_move, блок щитом).
/// Без связки с профилем герой стоит на HeroDef: стартовые основные, пара оружия, щит из сцены. В заходе характеристики,
/// оружие и щит задаёт связка HeroProfileBinder (фича items) через SetWeaponInSlot, Stats и Shield.SetDef.
/// Оба слота пусты — атака ничего не делает (TryAttack возвращает false), ошибок нет.
/// Мана в дочернем ManaComponent (максимум и восстановление из характеристик); тратят её способности захода.
/// Выстрел снарядом любого оружия герой пересылает сигналом ShotFired — для способностей «при выстреле».
/// Дополнительные жизни (шаг 8): смертельный удар при запасе жизней не убивает — герой воскресает на месте (Revived).
/// Модель (узел Model, <see cref="HeroModel"/>) своя у каждого класса: её ставит <see cref="SetupModel"/>, в hero.tscn — рыцарь.
/// Шаг 14: <see cref="SetInputLocked"/> на время перехода между комнатами отключает управление (бег, атаку, ПКМ, смену
/// оружия, прицел); гравитация, смерть и воскрешение работают как обычно.
/// </summary>
public partial class Hero : CharacterBody3D
{
    [Signal] public delegate void DiedEventHandler();

    /// <summary>
    /// Оружие героя нанесло урон: удар меча, попадание снаряда. Пересылает Weapon.HitLanded текущего оружия
    /// и прежнего, пока оно не удалено (стрела, выпущенная до смены оружия, тоже считается).
    /// При смене оружия герой переподписывается сам, внешним подписчикам ничего делать не нужно.
    /// Не путать с уроном по самому герою: его сообщают Health (HealthChanged) и HurtboxComponent (HitTaken).
    /// </summary>
    [Signal] public delegate void DamageDealtEventHandler(HurtboxComponent target, float damage, bool isCritical);

    /// <summary>
    /// Изменилось оружие героя: смена слота (SwapWeapon) или замена оружия в слоте (SetWeaponInSlot).
    /// Что именно, подписчик читает сам: ActiveSlot, Weapon, GetWeapon(slot).
    /// </summary>
    [Signal] public delegate void WeaponsChangedEventHandler();

    /// <summary>
    /// Оружие героя выпустило снаряд обычной атакой: пересылает Weapon.ProjectileFired любого оружия героя
    /// (как DamageDealt). weapon — чьё это оружие (по нему видно тип), projectile — снаряд сразу после запуска:
    /// его позиция — точка вылета, Direction — направление. Дополнительные снаряды способностей сюда не приходят.
    /// Источник события «при выстреле» для способностей (шаг 8).
    /// </summary>
    [Signal] public delegate void ShotFiredEventHandler(Weapon weapon, Projectile projectile);

    /// <summary>Сколько слотов оружия у героя.</summary>
    public const int SlotCount = 2;

    /// <summary>Стартовые основные характеристики и правила производных.</summary>
    [Export] private HeroDef _def = null!;

    /// <summary>Во сколько раз падает скорость бега во время замаха.</summary>
    [Export] private float _attackMoveFactor = 0.4f;

    /// <summary>Если курсор ближе к герою, чем это расстояние (м), направление взгляда не меняется.</summary>
    [Export] private float _aimDeadZone = 0.3f;

    /// <summary>Высота плоскости прицела над ногами героя, м. Примерно уровень груди врага.</summary>
    [Export] private float _aimPlaneHeight = 1.2f;

    /// <summary>Скорость сглаживания параметра смешивания анимаций, 1/с. Больше — резче.</summary>
    [Export] private float _blendSmoothing = 10f;

    [Export] private AnimationTree _animationTree = null!;

    /// <summary>
    /// Модель героя (узел Model, сцена-обёртка из features/player/models/): скелет, клипы, куда класть оружие и щит.
    /// В hero.tscn — рыцарь; модель класса ставит <see cref="SetupModel"/>. Мигает во время неуязвимости.
    /// </summary>
    [Export] private HeroModel _model = null!;
    [Export] private HealthComponent _health = null!;
    [Export] private StatsComponent _stats = null!;
    [Export] private HurtboxComponent _hurtbox = null!;
    [Export] private Shield _shield = null!;

    /// <summary>Мана: тратят применяемые способности (шаг 8).</summary>
    [Export] private ManaComponent _mana = null!;

    /// <summary>Перекат — приём на ПКМ, если его задал класс (шаг 13).</summary>
    [Export] private DodgeRoll _dodgeRoll = null!;

    /// <summary>Барьер — приём на ПКМ, если его задал класс (шаг 13).</summary>
    [Export] private Barrier _barrier = null!;

    /// <summary>
    /// Приём на ПКМ без связки с профилем (тестовые сцены): в hero.tscn — блок щитом. В заходе его заменяет приём
    /// класса героя (<see cref="SetupMove"/> из корня захода). Пусто — ПКМ ничего не делает.
    /// </summary>
    [Export] private HeroMoveDef? _move;

    private static readonly StringName BlendPositionParam = "parameters/Move/blend_position";
    private static readonly StringName AttackRequestParam = "parameters/Attack/request";
    private static readonly StringName AttackSpeedParam = "parameters/AttackSpeed/scale";
    private static readonly StringName LifeRequestParam = "parameters/Life/transition_request";
    private static readonly StringName BlockAmountParam = "parameters/Block/blend_amount";
    private static readonly StringName BlockHitRequestParam = "parameters/BlockHit/request";
    private static readonly StringName DodgeRequestParam = "parameters/Dodge/request";
    private static readonly StringName DodgeSpeedParam = "parameters/DodgeSpeed/scale";
    // Клип рывка в дереве анимаций hero.tscn: его длина нужна, чтобы уложить клип в длительность переката.
    private static readonly StringName DodgeClipNode = "DodgeClip";
    // Узел клипа атаки в дереве анимаций hero.tscn: его Animation меняется на клип текущего оружия.
    private static readonly StringName AttackClipNode = "AttackClip";
    private const string LifeAliveState = "alive";
    private const string LifeDeadState = "dead";

    // Оружие в слотах и их модели в руке. Пустой слот — null. Массив ссылок, как std::array<Weapon*, 2> в C++.
    private readonly Weapon?[] _slots = new Weapon?[SlotCount];
    private readonly Node3D?[] _slotModels = new Node3D?[SlotCount];
    private int _activeSlot;

    // Текущее оружие (в руках). null — оба слота пусты.
    private Weapon? _weapon;

    // Текущее оружие, на AttackStarted которого герой подписан: при смене отписываемся от него.
    private Weapon? _boundWeapon;

    // Куда оружие кладёт снаряды; раздаётся обоим слотам и новому оружию при замене.
    private Node? _projectileParent;

    // Длина клипа атаки текущего оружия при скорости 1, с. 0 — неизвестна.
    private float _attackClipLength;

    // Всё оружие, на HitLanded которого герой подписан: текущее и прежнее, пока его не удалили.
    // HashSet — как std::unordered_set в C++, сравнивает узлы по ссылке.
    private readonly HashSet<Weapon> _hitSubscribed = new();

    private Vector2 _blendPosition;
    private float _blockBlend;
    private bool _isDead;

    // Последний прицел: точка на плоскости прицела, точка пола и есть ли прицел. Его получает оружие при атаке.
    // default(WeaponAim) — все поля нулевые, HasAim = false: прицела ещё не было.
    private WeaponAim _aim;

    // Нажатие attack дошло до _UnhandledInput (его не забрал интерфейс), и кнопка ещё держится.
    private bool _attackHeld;

    // То же для block: щелчок ПКМ, забранный интерфейсом, щит не поднимает.
    private bool _blockHeld;

    // Нажатие block дошло до _UnhandledInput и ещё не обработано: перекат и барьер срабатывают по нажатию, а не
    // по удержанию. Снимается в ближайшем физическом кадре, сработал приём или отказал (перезарядка, нет маны).
    private bool _movePressed;

    // Шаг 14: управление заблокировано (переход между комнатами), см. SetInputLocked.
    private bool _inputLocked;

    /// <summary>Здоровье героя: для полоски HP и всего, что слушает HealthChanged и Died.</summary>
    // Свойство только для чтения через =>: снаружи можно взять компонент, но не подменить ссылку.
    public HealthComponent Health => _health;

    /// <summary>Зона получения урона героя: множитель входящего урона ставят эффекты талантов.</summary>
    public HurtboxComponent Hurtbox => _hurtbox;

    /// <summary>Характеристики героя: читать итог, менять базы основных, вешать модификаторы.</summary>
    public StatsComponent Stats => _stats;

    public bool IsDead => _isDead;

    /// <summary>
    /// Управление героем заблокировано (<see cref="SetInputLocked"/>): бег, атака, приём на ПКМ, смена оружия и прицел
    /// не работают. Способности Q/E читает не герой: их контроллер сам смотрит на это свойство.
    /// </summary>
    public bool IsInputLocked => _inputLocked;

    /// <summary>Оружие в руках героя (из слота ActiveSlot), только для чтения ссылки. null — оба слота пусты.</summary>
    // Свойство называется так же, как его тип: в C# это допустимо (в C++ пришлось бы писать class Weapon).
    public Weapon? Weapon => _weapon;

    /// <summary>Номер слота (0 или 1), чьё оружие сейчас в руках.</summary>
    public int ActiveSlot => _activeSlot;

    /// <summary>Есть ли прицел: курсор вне мёртвой зоны и попал на плоскость прицела. Для проверок.</summary>
    public bool HasAim => _aim.HasAim;

    /// <summary>
    /// Точка прицела на плоскости прицела (AimPlaneHeight над ногами). Имеет смысл, только если HasAim:
    /// без прицела — нулевой вектор. Нужна способностям, которые летят в точку курсора (огненный шар).
    /// </summary>
    public Vector3 AimPoint => _aim.AimPoint;

    /// <summary>Точка пола под курсором. Как и AimPoint, имеет смысл, только если HasAim.</summary>
    public Vector3 AimFloorPoint => _aim.FloorPoint;

    /// <summary>Высота плоскости прицела над ногами героя, м.</summary>
    public float AimPlaneHeight => _aimPlaneHeight;

    /// <summary>Мана героя: для применяемых способностей и полоски маны.</summary>
    public ManaComponent Mana => _mana;

    /// <summary>
    /// Куда оружие героя кладёт снаряды и удары по площади: узел мира, который переживает смену оружия.
    /// Раздаётся обоим слотам и каждому новому оружию. null — текущая сцена дерева (запасной вариант Weapon).
    /// </summary>
    public Node? ProjectileParent
    {
        get => _projectileParent;
        set
        {
            _projectileParent = value;
            for (int i = 0; i < SlotCount; i++)
            {
                if (SlotWeapon(i) is Weapon weapon)
                    weapon.ProjectileParent = value;
            }
        }
    }

    /// <summary>Щит героя: прочность и пробитие для HUD, только для чтения ссылки.</summary>
    public Shield Shield => _shield;

    /// <summary>Перекат героя (работает, если это приём класса): для HUD и событий боя.</summary>
    public DodgeRoll DodgeRoll => _dodgeRoll;

    /// <summary>Барьер героя (работает, если это приём класса): для HUD и событий боя.</summary>
    public Barrier Barrier => _barrier;

    /// <summary>Приём на ПКМ сейчас; null — ПКМ ничего не делает.</summary>
    public HeroMoveDef? SecondaryMove => _move;

    public override void _Ready()
    {
        AddToGroup(Groups.Hero);

        // Основные по умолчанию — общая база из правил уровней (level_rules.tres): так стоит герой без профиля
        // (тестовые сцены). В заходе их заменит связка с профилем, а там стартовая база — из данных класса героя
        // (HeroClassDef.BaseStrength…BaseEndurance, docs/Механизмы/Классы героя.md).
        if (_def?.StatRules == null || _def.Levels == null)
        {
            GD.PushError($"{Name}: не задан HeroDef (_def), его StatRules или Levels. Характеристики героя нулевые.");
        }
        else
        {
            LevelRules levels = _def.Levels.ToSpec();
            _stats.Setup(_def.StatRules.ToSpec(), levels.StartingPrimary(StatId.Strength), levels.StartingPrimary(StatId.Agility),
                levels.StartingPrimary(StatId.Intelligence), levels.StartingPrimary(StatId.Endurance));
        }
        // Меш щита в руке — из модели героя: щит показывает его, пока доступен.
        _shield.SetModel(_model.ShieldModel);
        // Щит читает максимум прочности из характеристик, поэтому после их Setup; доступность выставит BindWeapon.
        _shield.Setup(_stats);
        // Мана тоже читает максимум из характеристик: после их Setup.
        _mana.Setup(_stats, _health);
        // Шаг 13: приёмы на ПКМ. Перекат двигает тело героя и даёт неуязвимость, барьер берёт предел из характеристик
        // и тратит ману. Какой из них (или щит) работает и кто перехватывает удары, решает SetupMove.
        _dodgeRoll.Setup(this, _health);
        _barrier.Setup(_stats, _mana, _health);
        SetupMove(_move);

        // Оружие после характеристик: оно сразу получает владельца и скорость атаки.
        _slots[0] = _def?.Weapon1 != null ? CreateWeapon(_def.Weapon1, 0) : null;
        _slots[1] = _def?.Weapon2 != null ? CreateWeapon(_def.Weapon2, 1) : null;
        _activeSlot = _slots[0] == null && _slots[1] != null ? 1 : 0;
        BindWeapon(_slots[_activeSlot]);

        // Узел перехода стартует без выбранного состояния и тогда ничего не выводит: выбираем «жив» явно.
        _animationTree.Set(LifeRequestParam, LifeAliveState);

        // Здоровье — дочерний узел, живёт столько же, сколько герой: отписка не нужна.
        // += на событии C# — подписка, как добавить обработчик в список (в C++ — std::vector<std::function>).
        _health.Died += OnHealthDied;
        _health.HealthChanged += OnHealthChanged;
        // Блок характеристик — объект компонента-ребёнка и живёт столько же: отписка не нужна.
        _stats.Block.Changed += OnStatChanged;
        // Зона получения урона — дочерний узел, отписка не нужна.
        _hurtbox.HitBlocked += OnHitBlocked;
        // Шаг 8: смертельный удар сперва решает дополнительная жизнь.
        _health.DeathGuard = TryUseExtraLife;
    }

    // Нажатие ловится здесь, а не опросом Input: щелчок, который забрала кнопка интерфейса, сюда не доходит
    // и удара не даёт. Input.IsActionPressed видит кнопку мыши зажатой в любом случае.
    public override void _UnhandledInput(InputEvent @event)
    {
        // Нажатия во время блокировки не запоминаются: после снятия нужна новая (см. SetInputLocked).
        if (_inputLocked)
            return;
        if (@event.IsActionPressed(InputActions.Attack))
            _attackHeld = true;
        if (@event.IsActionPressed(InputActions.Block))
        {
            _blockHeld = true;
            _movePressed = true;
        }
        // IsActionPressed без allowEcho не видит повторов зажатой клавиши: одно нажатие — одна смена.
        if (@event.IsActionPressed(InputActions.SwapWeapon) && !_isDead)
            SwapWeapon();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        // Сначала прицел, потом удар: замах уходит туда, куда указывал курсор в кадре нажатия.
        AimAtScreenPoint(GetViewport().GetMousePosition());
        // Щит и приёмы до удара: поднятый в этом кадре щит или начатый перекат уже не дают ударить.
        UpdateShield();
        UpdateMovePress();
        // Удержание ЛКМ бьёт повторно: оружие само откажет, пока идёт замах или задержка.
        // Флаг снимается после попытки удара: короткий щелчок, отпущенный до этого кадра, всё равно бьёт.
        if (_attackHeld)
        {
            TryAttack();
            if (!Input.IsActionPressed(InputActions.Attack))
                _attackHeld = false;
        }
        Move(dt);
        UpdateAnimation(dt);
        UpdateInvulnerabilityBlink(dt);
    }

    /// <summary>
    /// Начинает атаку текущим оружием по последнему прицелу. Тот же путь, что и ЛКМ. Возвращает false, если атака
    /// не начата (герой мёртв, управление заблокировано, поднят щит, оружия нет, оружие отказало).
    /// Без прицела (курсор в мёртвой зоне или ещё ни разу не попал на плоскость) — WeaponAim.None: точка прицела
    /// впереди героя на дальности оружия, точка пола под ногами.
    /// </summary>
    public bool TryAttack()
    {
        // С поднятым щитом атаковать нельзя (DESIGN.md, 5), во время переката тоже (DESIGN.md, 6.6).
        if (_isDead || _inputLocked || _shield.IsRaised || _dodgeRoll.IsRolling || _weapon == null)
            return false;

        WeaponAim aim = _aim.HasAim
            ? _aim
            : WeaponAim.None(GlobalPosition, -GlobalBasis.Z, _weapon.Range, _aimPlaneHeight);
        return _weapon.TryAttack(aim);
    }

    /// <summary>
    /// Прицел по экранной точке: луч камеры через неё пересекается с плоскостью прицела (_aimPlaneHeight над ногами)
    /// и с полом на высоте ног. Герой поворачивается к первой точке; обе запоминаются для оружия.
    /// Курсор ближе мёртвой зоны (по точке на плоскости прицела) прицел сбрасывает: HasAim = false.
    /// Во время атаки (Weapon.IsBusy), после смерти и при заблокированном управлении ничего не делает: атака идёт туда,
    /// куда герой смотрел при нажатии.
    /// </summary>
    public void AimAtScreenPoint(Vector2 screenPoint)
    {
        if (!CanAim())
            return;

        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera == null)
            return;

        Vector3 rayOrigin = camera.ProjectRayOrigin(screenPoint);
        Vector3 rayNormal = camera.ProjectRayNormal(screenPoint);

        // Камера наклонена: на уровне ног курсор на груди врага указывает в пол за его спиной,
        // поэтому направление и снаряды берут плоскость на высоте груди.
        // Vector3? — значение, которого может не быть (как std::optional); is not ... — нет пересечения.
        var aimPlane = new Plane(Vector3.Up, GlobalPosition.Y + _aimPlaneHeight);
        if (aimPlane.IntersectsRay(rayOrigin, rayNormal) is not Vector3 aimPoint)
            return;

        // Удар по площади бьёт в пол ровно под курсором: тот же луч, плоскость на высоте ног.
        var floorPlane = new Plane(Vector3.Up, GlobalPosition.Y);
        Vector3 floorPoint = floorPlane.IntersectsRay(rayOrigin, rayNormal) is Vector3 hit
            ? hit
            : new Vector3(aimPoint.X, GlobalPosition.Y, aimPoint.Z);

        SetAim(aimPoint, floorPoint);
    }

    /// <summary>
    /// Прицел в точку мира без камеры (для ботов и проверок): берутся её X и Z, точка прицела — на высоте
    /// плоскости прицела, точка пола — на высоте ног. Мёртвая зона и условия те же, что у AimAtScreenPoint.
    /// </summary>
    public void AimAtWorldPoint(Vector3 point)
    {
        if (!CanAim())
            return;

        SetAim(new Vector3(point.X, GlobalPosition.Y + _aimPlaneHeight, point.Z), new Vector3(point.X, GlobalPosition.Y, point.Z));
    }

    // ?. и == true: null у оружия значит «не занято» (bool? в C# — как std::optional<bool>).
    // Во время переката герой смотрит туда, куда катится: прицел вернётся после рывка.
    private bool CanAim() => !_isDead && !_inputLocked && _weapon?.IsBusy != true && !_dodgeRoll.IsRolling;

    private void SetAim(Vector3 aimPoint, Vector3 floorPoint)
    {
        Vector3 toPoint = aimPoint - GlobalPosition;
        toPoint.Y = 0f;
        if (toPoint.Length() < _aimDeadZone)
        {
            // Курсор у самых ног: взгляд прежний, оружие бьёт вперёд на свою дальность, удар по площади — под ноги.
            _aim = default;
            return;
        }

        _aim = new WeaponAim(aimPoint, floorPoint, true);

        // Перед героя — локальная −Z (соглашение Godot). Поворот на угол a вокруг Y
        // переводит −Z в (−sin a, 0, −cos a), отсюда a = atan2(−x, −z).
        Rotation = new Vector3(0f, Mathf.Atan2(-toPoint.X, -toPoint.Z), 0f);
    }

    // ---------- Слоты оружия ----------

    /// <summary>Оружие в слоте (0 или 1); null — слот пуст или номер вне диапазона.</summary>
    public Weapon? GetWeapon(int slot) => slot >= 0 && slot < SlotCount ? SlotWeapon(slot) : null;

    /// <summary>
    /// Берёт в руки оружие другого слота. Прерывает текущую атаку (Cancel): стрела, которая не вылетела, не вылетит,
    /// каст прерван. Выпущенные снаряды долетают и дают DamageDealt. Второй слот пуст — ничего не делает.
    /// У каждого оружия своя задержка: она идёт и у выключенного, поэтому смена туда-обратно её не обходит.
    /// </summary>
    public void SwapWeapon()
    {
        int other = OtherSlot(_activeSlot);
        if (SlotWeapon(other) is not Weapon next)
            return;

        _activeSlot = other;
        BindWeapon(next);
        EmitSignalWeaponsChanged();
    }

    /// <summary>
    /// Заменяет оружие в слоте новым из описания (null — слот пуст). Старое прерывается и удаляется
    /// (его снаряды, ещё летящие, урон наносят, но DamageDealt уже не дают). Если слот в руках — новое сразу в руках;
    /// если в руках оказался пустой слот, а во втором есть оружие, в руки берётся второе.
    /// Вызывать после _Ready героя.
    /// </summary>
    public void SetWeaponInSlot(int slot, WeaponDef? def)
    {
        if (slot < 0 || slot >= SlotCount)
        {
            GD.PushError($"{Name}: нет слота оружия {slot}, слотов {SlotCount}.");
            return;
        }

        Weapon? old = SlotWeapon(slot);
        Node3D? oldModel = _slotModels[slot];
        if (old != null)
        {
            old.Cancel();
            // Имя Weapon1/Weapon2 нужно новому узлу, а старый удалится только в конце кадра.
            old.Name = $"{old.Name}Removed";
        }
        if (oldModel != null && IsInstanceValid(oldModel))
        {
            oldModel.Visible = false;
            oldModel.Name = $"{oldModel.Name}Removed";
        }
        _slotModels[slot] = null;

        _slots[slot] = def != null ? CreateWeapon(def, slot) : null;

        if (slot == _activeSlot || SlotWeapon(_activeSlot) == null)
        {
            // В руки — оружие этого слота, а если он теперь пуст — второго (если есть).
            int active = SlotWeapon(slot) == null && SlotWeapon(OtherSlot(slot)) != null ? OtherSlot(slot) : slot;
            _activeSlot = active;
            BindWeapon(SlotWeapon(active));
        }
        else
        {
            UpdateHandModels();
        }

        // Удаление после BindWeapon: прежнее оружие уже отвязано (Cancel, отписка), удалить его безопасно.
        old?.QueueFree();
        if (oldModel != null && IsInstanceValid(oldModel))
            oldModel.QueueFree();

        EmitSignalWeaponsChanged();
    }

    private static int OtherSlot(int slot) => (slot + 1) % SlotCount;

    // Оружие слота, если оно есть и ещё не удалено движком.
    private Weapon? SlotWeapon(int slot)
    {
        Weapon? weapon = _slots[slot];
        return weapon != null && IsInstanceValid(weapon) ? weapon : null;
    }

    // Создаёт оружие из описания дочерним узлом героя (WeaponN) в его начале координат, выключенным,
    // и модель для руки под WeaponHold модели героя (скрытой). В руки его берёт BindWeapon.
    private Weapon? CreateWeapon(WeaponDef def, int slot)
    {
        if (def.WeaponScene == null)
        {
            GD.PushError($"{Name}: в {def.Id} не задан WeaponScene, слот {slot + 1} пуст.");
            return null;
        }

        // Instantiate без типа и проверка is: корень сцены может оказаться не оружием, тогда слот пуст, а не исключение.
        Node node = def.WeaponScene.Instantiate();
        if (node is not Weapon weapon)
        {
            GD.PushError($"{Name}: корень WeaponScene в {def.Id} — не Weapon ({node.GetType().Name}), слот {slot + 1} пуст.");
            node.Free();
            return null;
        }

        weapon.Name = $"Weapon{slot + 1}";
        // Setup до добавления в дерево: _Ready оружия второй раз его не позовёт и урон не затрёт.
        weapon.Setup(def);
        weapon.Enabled = false;
        weapon.ProjectileParent = _projectileParent;
        AddChild(weapon);
        weapon.SetWielder(_stats);
        weapon.AttackSpeed = _stats.Block.Get(StatId.AttackSpeed);
        SubscribeHits(weapon);

        if (def.Model != null)
        {
            var model = def.Model.Instantiate<Node3D>();
            model.Name = $"Weapon{slot + 1}Model";
            model.Transform = def.ModelTransform;
            model.Visible = false;
            _model.WeaponHold.AddChild(model);
            _slotModels[slot] = model;
        }

        return weapon;
    }

    // Видна только модель оружия в руках.
    private void UpdateHandModels()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            Node3D? model = _slotModels[i];
            if (model != null && IsInstanceValid(model))
                model.Visible = _weapon != null && SlotWeapon(i) == _weapon;
        }
    }

    // Поднимает щит, пока держится ПКМ, и опускает, когда её отпустили. Щит сам откажет, пока пробит:
    // если ПКМ всё ещё зажата, он поднимется сам, как только пробитие кончится.
    private void UpdateShield()
    {
        bool wantRaised = _blockHeld && !_isDead && !_inputLocked && _shield.Available;
        if (wantRaised && !_shield.IsRaised)
        {
            // Поднятие щита прерывает замах: удар и блок одновременно не бывают.
            if (_shield.Raise())
            {
                _weapon?.Cancel();
                _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
            }
        }
        else if (!wantRaised && _shield.IsRaised)
        {
            _shield.Lower();
        }

        // Флаг снимается после попытки, как у атаки: короткий щелчок всё равно поднимет щит на кадр.
        if (_blockHeld && !Input.IsActionPressed(InputActions.Block))
            _blockHeld = false;
    }

    // ---------- Приём на ПКМ (шаг 13) ----------

    /// <summary>
    /// Ставит приём на ПКМ: блок щитом (<see cref="ShieldBlockMoveDef"/>), перекат (<see cref="DodgeRollMoveDef"/>)
    /// или барьер (<see cref="BarrierMoveDef"/>); null — ПКМ ничего не делает. Узел приёма выбирается по типу ресурса,
    /// остальные выключаются: поднятый щит опускается, рывок обрывается, барьер гаснет. Удары перехватывает барьер,
    /// если он приём, иначе щит (он сам пропускает удар, пока не поднят). Зовёт корень захода по классу героя
    /// (HeroClassDef.SecondaryMove); без него — _Ready с приёмом из сцены. Тот же приём второй раз ничего не меняет.
    /// </summary>
    public void SetupMove(HeroMoveDef? move)
    {
        // Тот же приём повторно — ранний выход: зажатое нажатие не сбрасывается, узлы не трогаются.
        if (_moveApplied && move == _move)
            return;
        _moveApplied = true;
        _move = move;
        // as — приведение, которое при чужом типе даёт null, а не исключение (как dynamic_cast указателя в C++).
        _shield.ClassAllows = move is ShieldBlockMoveDef;
        _dodgeRoll.SetDef(move as DodgeRollMoveDef);
        _barrier.SetDef(move as BarrierMoveDef);
        _hurtbox.Guard = move is BarrierMoveDef && _barrier.Available ? _barrier : _shield;
        _movePressed = false;
    }

    // Приём уже ставился (в _Ready или корнем захода): до этого _move из сцены ещё не применён к узлам.
    private bool _moveApplied;

    // ---------- Блокировка управления (шаг 14) ----------

    /// <summary>
    /// Блокирует (<c>true</c>) или возвращает (<c>false</c>) управление героем: на время перехода между комнатами.
    /// Повторный вызов с тем же значением ничего не делает.
    /// <para>
    /// При блокировке: идущий замах прерывается (как при поднятии щита), рывок переката обрывается (маска тела прежняя,
    /// перезарядка идёт), поднятый щит опускается в ближайшем физическом кадре, барьер остаётся и гаснет по своим
    /// правилам (время или предел). Пока заблокировано, герой не бежит (скорость по X и Z — ноль, гравитация как
    /// обычно), не атакует (<see cref="TryAttack"/> → false), не поднимает щит, не катится, не поднимает барьер, не меняет
    /// оружие и не поворачивается за прицелом. Смерть и воскрешение идут как обычно и блокировку не снимают.
    /// </para>
    /// <para>
    /// Запомненные нажатия атаки и ПКМ сбрасываются, а нажатия во время блокировки не запоминаются. После снятия бег
    /// сразу идёт по зажатым клавишам (их опрашивают каждый кадр), а атака, ПКМ и смена оружия — только по новому
    /// нажатию: кнопка, зажатая во время блокировки, не бьёт и щит не поднимает, пока её не отпустят и не нажмут.
    /// </para>
    /// </summary>
    public void SetInputLocked(bool locked)
    {
        if (locked == _inputLocked)
            return;
        _inputLocked = locked;
        _attackHeld = false;
        _blockHeld = false;
        _movePressed = false;
        if (!locked)
            return;

        // Как при смерти, но без выключения оружия: рывок обрывается, замах прерывается, горизонтальная скорость — ноль.
        if (_dodgeRoll.IsRolling)
        {
            _dodgeRoll.Cancel();
            _animationTree.Set(DodgeRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
        }
        if (_weapon?.IsBusy == true)
        {
            _weapon.Cancel();
            _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
        }
        Vector3 velocity = Velocity;
        velocity.X = 0f;
        velocity.Z = 0f;
        Velocity = velocity;
    }

    // ---------- Модель героя ----------

    /// <summary>
    /// Ставит модель героя из сцены-обёртки (features/player/models/, корень — <see cref="HeroModel"/>): узел Model
    /// заменяется новым на том же месте и с тем же поворотом, прежний удаляется — анимируемый скелет у героя один.
    /// Модели оружия переезжают в руку новой модели, щит берёт её меш, дерево анимаций перечитывает клипы и кости
    /// новой модели (скелет и имена клипов у моделей KayKit общие). null или та же сцена — ничего не меняет.
    /// Корень сцены не HeroModel или в нём не задан WeaponHold — ошибка в журнале, модель прежняя.
    /// Зовёт корень захода по классу героя (HeroClassDef.Model) после _Ready героя; без него герой — модель из hero.tscn.
    /// </summary>
    public void SetupModel(PackedScene? scene)
    {
        if (scene == null || scene.ResourcePath == _model.SceneFilePath)
            return;

        // Всё, без чего замену не довести до конца, проверяется до снятия прежней модели: при ошибке герой остаётся
        // с прежней моделью целиком, а не наполовину заменённым.
        Node node = scene.Instantiate();
        if (node is not HeroModel model)
        {
            GD.PushError($"{Name}: корень сцены модели {scene.ResourcePath} — не HeroModel ({node.GetType().Name}), модель прежняя.");
            node.Free();
            return;
        }
        // _weaponHold объявлен null!, но в сцене его могут не задать: проверка на месте, до изменений. Меш щита
        // необязателен (ShieldModel null — щита в руке нет).
        if (model.WeaponHold == null)
        {
            GD.PushError($"{Name}: в сцене модели {scene.ResourcePath} не задан WeaponHold (_weaponHold), модель прежняя.");
            model.Free();
            return;
        }

        HeroModel old = _model;
        int index = old.GetIndex();
        // Имя Model нужно новому узлу сразу: на него указывают пути дерева анимаций (root_node, anim_player).
        RemoveChild(old);
        model.Name = old.Name;
        model.Transform = old.Transform;
        AddChild(model);
        MoveChild(model, index);
        _model = model;

        // Модели оружия — дети WeaponHold прежней модели: переезжают со своим локальным положением (хват общий).
        for (int i = 0; i < SlotCount; i++)
        {
            Node3D? weaponModel = _slotModels[i];
            if (weaponModel == null || !IsInstanceValid(weaponModel))
                continue;
            // Reparent — снять с прежнего родителя и добавить новому; false — сохранить локальное положение, а не мировое.
            weaponModel.Reparent(model.WeaponHold, false);
        }
        _shield.SetModel(model.ShieldModel);

        // Новый AnimationPlayer по тому же пути дерево подхватило бы само, но только в следующем кадре. Повторная
        // установка путей берёт библиотеки клипов новой модели и сбрасывает кеш дорожек сразу: клип атаки ниже ищется
        // уже в клипах новой модели. Состояния узлов дерева (жив, идущий приём) не сбрасываются.
        NodePath player = _animationTree.AnimPlayer;
        NodePath root = _animationTree.RootNode;
        _animationTree.AnimPlayer = player;
        _animationTree.RootNode = root;
        if (_weapon != null)
        {
            ApplyAttackClip(_weapon);
            ApplyAttackSpeed();
        }

        // Прежняя модель вне дерева и не анимируется; удаляется в конце кадра вместе с остатками удалённого оружия.
        old.QueueFree();
    }

    // Нажатие ПКМ для приёмов «по нажатию»: перекат и барьер. Щит держится удержанием (UpdateShield).
    private void UpdateMovePress()
    {
        if (!_movePressed)
            return;
        _movePressed = false;
        if (_isDead || _inputLocked)
            return;

        if (_dodgeRoll.Available)
            TryStartDodge();
        else if (_barrier.Available)
            _barrier.TryRaise();
    }

    // Рывок в сторону движения (WASD), а если герой стоит — от курсора (от точки прицела); без прицела — назад от взгляда.
    private void TryStartDodge()
    {
        Vector2 input = Input.GetVector(InputActions.MoveLeft, InputActions.MoveRight, InputActions.MoveUp, InputActions.MoveDown);
        Vector3 direction;
        if (input.LengthSquared() > 1e-6f)
            direction = new Vector3(input.X, 0f, input.Y);
        else if (_aim.HasAim)
            direction = GlobalPosition - _aim.AimPoint;
        else
            direction = GlobalBasis.Z;
        direction.Y = 0f;
        // Курсор ровно над героем (мёртвая зона прицела отключена в проверках): направление — назад от взгляда.
        if (direction.LengthSquared() < 1e-6f)
            direction = GlobalBasis.Z;

        if (!_dodgeRoll.TryStart(direction))
            return;

        // Рывок прерывает замах, как поднятие щита: удар и перекат одновременно не бывают.
        _weapon?.Cancel();
        _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
        Vector3 dir = _dodgeRoll.Direction;
        Rotation = new Vector3(0f, Mathf.Atan2(-dir.X, -dir.Z), 0f);
        PlayDodgeAnimation();
    }

    // Клип рывка укладывается в длительность переката: скорость = длина клипа / длительность.
    private void PlayDodgeAnimation()
    {
        float duration = _dodgeRoll.Def?.Duration ?? 0f;
        float length = 0f;
        if (_animationTree.TreeRoot is AnimationNodeBlendTree tree
            && tree.GetNode(DodgeClipNode) is AnimationNodeAnimation clip
            && _animationTree.HasAnimation(clip.Animation))
            length = (float)_animationTree.GetAnimation(clip.Animation).Length;
        _animationTree.Set(DodgeSpeedParam, duration > 0f && length > 0f ? length / duration : 1f);
        _animationTree.Set(DodgeRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Fire);
    }

    private void Move(float dt)
    {
        // GetVector нормирует длину до 1, поэтому по диагонали герой не быстрее.
        // Камера не вращается: «вверх по экрану» — это всегда мировая −Z.
        // Мёртвый герой ввод не читает, но гравитация на него действует. Так же при заблокированном управлении.
        Vector2 input = _isDead || _inputLocked
            ? Vector2.Zero
            : Input.GetVector(InputActions.MoveLeft, InputActions.MoveRight, InputActions.MoveUp, InputActions.MoveDown);

        float moveSpeed = MoveSpeed;
        float speed = moveSpeed;
        if (_shield.IsRaised)
            speed *= _shield.MoveSpeedFactor;
        else if (_weapon?.IsBusy == true)
            speed *= _attackMoveFactor;

        Vector3 velocity = Velocity;
        velocity.X = input.X * speed;
        velocity.Z = input.Y * speed;
        // Перекат: постоянная скорость рывка вместо бега. Стены его останавливают (обычный MoveAndSlide).
        if (_dodgeRoll.IsRolling)
        {
            Vector3 roll = _dodgeRoll.Velocity;
            velocity.X = roll.X;
            velocity.Z = roll.Z;
        }
        if (IsOnFloor())
            velocity.Y = 0f;
        else
            velocity += GetGravity() * dt;

        Velocity = velocity;
        MoveAndSlide();
    }

    private void UpdateAnimation(float dt)
    {
        // Скорость в осях героя: X — вправо, Y — вперёд (локальная −Z).
        Vector3 local = GlobalBasis.Inverse() * Velocity;
        // При нулевой скорости бега делить нельзя: 0/0 даёт NaN, а Lerp от NaN уже не восстановится.
        float moveSpeed = MoveSpeed;
        Vector2 target = moveSpeed > 0f ? new Vector2(local.X, -local.Z) / moveSpeed : Vector2.Zero;

        // Экспоненциальное сглаживание: доля пути за кадр не зависит от частоты кадров.
        _blendPosition = _blendPosition.Lerp(target, 1f - Mathf.Exp(-_blendSmoothing * dt));
        _animationTree.Set(BlendPositionParam, _blendPosition);

        // Стойка со щитом смешивается поверх бега только для верхней части тела (фильтр узла Block в hero.tscn).
        float blockTarget = _shield.IsRaised ? 1f : 0f;
        _blockBlend = Mathf.Lerp(_blockBlend, blockTarget, 1f - Mathf.Exp(-_blendSmoothing * dt));
        _animationTree.Set(BlockAmountParam, _blockBlend);
    }

    // Скорость бега из характеристик, м/с. Читается каждый кадр: модификатор действует сразу. Отрицательная — ноль.
    private float MoveSpeed => Mathf.Max(_stats.Block.Get(StatId.MoveSpeed), 0f);

    private void OnStatChanged(StatId id)
    {
        if (id == StatId.AttackSpeed)
            ApplyAttackSpeed();
    }

    // Делает оружие текущим. Прежнее останавливается (Cancel, Enabled = false) и теряет подписку на AttackStarted,
    // но подписка на HitLanded остаётся у каждого оружия героя: стрела, выпущенная до смены, всё равно даст DamageDealt.
    // Зовётся из _Ready, SwapWeapon и SetWeaponInSlot. null — в руках ничего.
    // Щит доступен только с оружием ближнего боя (и если надет): при смене на лук или посох он опускается и прячется.
    private void BindWeapon(Weapon? weapon)
    {
        if (weapon != null && weapon == _boundWeapon)
            return;

        // IsInstanceValid — узел ещё не удалён движком. -= снимает подписку, как удалить обработчик из списка.
        if (_boundWeapon != null && IsInstanceValid(_boundWeapon))
        {
            _boundWeapon.Cancel();
            _boundWeapon.Enabled = false;
            _boundWeapon.AttackStarted -= OnAttackStarted;
            // Клип прежнего оружия не доигрывается поверх нового.
            _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
        }

        _weapon = weapon;
        _boundWeapon = weapon;
        // ?. — обращение, только если слева не null: оружие без описания щит не открывает.
        _shield.WeaponAllows = weapon?.Def?.Type == WeaponType.Melee;
        UpdateHandModels();
        if (weapon == null)
            return;

        weapon.SetWielder(_stats);
        weapon.Enabled = !_isDead;
        ApplyAttackClip(weapon);
        ApplyAttackSpeed();
        weapon.AttackStarted += OnAttackStarted;
        SubscribeHits(weapon);
    }

    // Подписка на попадания хранится в самом оружии и уходит вместе с ним, когда его удаляют
    // (оружие — дочерний узел героя и живёт не дольше него). Удалённые выбрасываем из списка.
    private void SubscribeHits(Weapon weapon)
    {
        _hitSubscribed.RemoveWhere(w => !IsInstanceValid(w));
        // Add вернёт false, если оружие уже было: второй подписки (и двойного DamageDealt) не будет.
        if (_hitSubscribed.Add(weapon))
        {
            weapon.HitLanded += OnWeaponHitLanded;
            // Выстрелы — по тому же правилу, что попадания: подписка у каждого оружия героя, уходит вместе с ним.
            weapon.ProjectileFired += projectile => OnWeaponProjectileFired(weapon, projectile);
        }
    }

    private void OnWeaponHitLanded(HurtboxComponent target, float damage, bool isCritical)
    {
        EmitSignalDamageDealt(target, damage, isCritical);
    }

    private void OnWeaponProjectileFired(Weapon weapon, Projectile projectile)
    {
        EmitSignalShotFired(weapon, projectile);
    }

    // Клип атаки — WeaponDef.AttackAnimation текущего оружия. Ресурс узла AttackClip в hero.tscn помечен
    // resource_local_to_scene: у каждого героя своя копия дерева, и правка не задевает других героев.
    private void ApplyAttackClip(Weapon weapon)
    {
        _attackClipLength = 0f;
        // is с объявлением переменной — как dynamic_cast с проверкой на nullptr в C++.
        if (_animationTree.TreeRoot is not AnimationNodeBlendTree tree
            || tree.GetNode(AttackClipNode) is not AnimationNodeAnimation clip)
        {
            GD.PushWarning($"{Name}: в дереве анимаций нет узла {AttackClipNode}, клип атаки не меняется.");
            return;
        }

        StringName? wanted = weapon.Def?.AttackAnimation;
        if (wanted != null && !wanted.IsEmpty)
        {
            if (_animationTree.HasAnimation(wanted))
                clip.Animation = wanted;
            else
                GD.PushWarning($"{Name}: нет анимации {wanted} для {weapon.Def?.Id}, клип атаки прежний ({clip.Animation}).");
        }

        if (_animationTree.HasAnimation(clip.Animation))
            _attackClipLength = (float)_animationTree.GetAnimation(clip.Animation).Length;
    }

    // Скорость атаки из характеристик — всем оружиям слотов: у выключенного идёт задержка, и она тоже ускоряется.
    // Оружие само считает не положительную скорость за 1.
    private void ApplyAttackSpeed()
    {
        float attackSpeed = _stats.Block.Get(StatId.AttackSpeed);
        for (int i = 0; i < SlotCount; i++)
        {
            if (SlotWeapon(i) is Weapon slotWeapon)
                slotWeapon.AttackSpeed = attackSpeed;
        }
        if (_weapon == null)
            return;
        _weapon.AttackSpeed = attackSpeed;

        // Клип укладывается в видимое действие оружия: длина клипа / (ActionDuration / AttackSpeed).
        // Длительность неизвестна — клип просто ускоряется вместе со скоростью атаки.
        float duration = _weapon.ActionDuration;
        float scale = duration > 0f && _attackClipLength > 0f
            ? _attackClipLength * _weapon.AttackSpeed / duration
            : _weapon.AttackSpeed;
        _animationTree.Set(AttackSpeedParam, scale);
    }

    // Щит принял удар: короткий клип отдачи поверх стойки. Удар, принятый барьером, отдачи щитом не даёт.
    private void OnHitBlocked(float absorbed, Vector3 sourcePosition)
    {
        if (_shield.IsRaised)
            _animationTree.Set(BlockHitRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Fire);
    }

    private void OnAttackStarted()
    {
        // Перечисление пишется в параметр дерева числом: Variant хранит его как int.
        _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Fire);
    }

    // HealthComponent.Restore() по контракту значит «снова жив»: положительное здоровье у мёртвого героя — оживление.
    private void OnHealthChanged(float current, float max)
    {
        if (!_isDead || current <= 0f)
            return;

        _isDead = false;
        if (_weapon != null)
            _weapon.Enabled = true;
        // Черновик: оживший герой получает полный, не пробитый щит.
        _shield.Reset();
        _animationTree.Set(LifeRequestParam, LifeAliveState);
    }

    private void OnHealthDied()
    {
        _isDead = true;
        // Выключение оружия прерывает текущую атаку (у меча гаснет зона атаки, приходит AttackEnded) и не даёт начать новую.
        // Оружие второго слота и так выключено.
        if (_weapon != null)
            _weapon.Enabled = false;
        _shield.Lower();
        // Шаг 13: рывок обрывается (маска тела прежняя), барьер гаснет; перезарядки идут дальше.
        _dodgeRoll.Cancel();
        _barrier.Cancel();
        _animationTree.Set(DodgeRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);

        Vector3 velocity = Velocity;
        velocity.X = 0f;
        velocity.Z = 0f;
        Velocity = velocity;

        _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
        _animationTree.Set(BlockHitRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
        _animationTree.Set(LifeRequestParam, LifeDeadState);

        EmitSignalDied();
    }

    // ---------- Дополнительная жизнь (шаг 8) ----------

    /// <summary>
    /// Герой воскрес вместо смерти: сгорела одна дополнительная жизнь, здоровье полное, идёт неуязвимость
    /// (HeroDef.ReviveInvulnerability). livesLeft — сколько жизней осталось. Died и Health.Died при этом не приходят.
    /// </summary>
    [Signal] public delegate void RevivedEventHandler(int livesLeft);

    /// <summary>Период мигания модели во время неуязвимости, с: столько видна и столько скрыта.</summary>
    [Export] private float _invulnerableBlinkPeriod = 0.1f;

    // Сколько дополнительных жизней сгорело в этом заходе. Новый заход — новая сцена и новый герой.
    private int _livesUsed;
    private float _blinkTime;

    /// <summary>
    /// Запас дополнительных жизней: характеристика ExtraLives (источник — только способность «Дополнительная жизнь», DESIGN.md §4) минус сгоревшие в этом заходе.
    /// На старте 0 (DESIGN.md, 4). Не меньше 0.
    /// </summary>
    // + 0,001 — допуск на сумму float-модификаторов: 0,9999 жизни — это ещё одна жизнь.
    public int ExtraLivesLeft => Mathf.Max(Mathf.FloorToInt(_stats.Block.Get(StatId.ExtraLives) + 0.001f) - _livesUsed, 0);

    /// <summary>Сколько дополнительных жизней сгорело в этом заходе.</summary>
    public int ExtraLivesUsed => _livesUsed;

    // Перехватчик смертельного урона HealthComponent: есть жизнь — сжечь её и воскресить, иначе смерть как раньше.
    private bool TryUseExtraLife()
    {
        if (_isDead || ExtraLivesLeft <= 0)
            return false;

        _livesUsed++;
        // Полное здоровье и неуязвимость до сигнала: обработчик Revived видит уже воскресшего героя.
        _health.Restore();
        _health.InvulnerableFor(_def?.ReviveInvulnerability ?? 0f);
        // Черновик, как при оживлении после смерти: полный, не пробитый, опущенный щит. Зажатая ПКМ поднимет его
        // в следующем кадре.
        _shield.Reset();
        _blinkTime = 0f;
        EmitSignalRevived(ExtraLivesLeft);
        return true;
    }

    // Мигание модели, пока идёт неуязвимость: видна полпериода, скрыта полпериода. Кончилась — снова видна.
    private void UpdateInvulnerabilityBlink(float dt)
    {
        // Неуязвимость переката не мигает: это рывок, а не «пощада» после воскрешения.
        if (!_health.IsInvulnerable || _invulnerableBlinkPeriod <= 0f || _dodgeRoll.IsRolling)
        {
            _model.Visible = true;
            return;
        }

        _blinkTime += dt;
        _model.Visible = Mathf.PosMod(_blinkTime, 2f * _invulnerableBlinkPeriod) < _invulnerableBlinkPeriod;
    }
}
