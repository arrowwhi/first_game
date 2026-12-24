using Game.Core.Stats;
using Game.Shared;
using Godot;
using Godot.Collections;

namespace Game.Enemies;

/// <summary>
/// Корень любого врага: тело, движение, повороты, клипы, вспышка, характеристики и сигналы.
/// Что враг делает, решает конечный автомат (<see cref="EnemyStateMachine"/> и его состояния),
/// а Enemy даёт состояниям помощники: идти к точке по сетке, задать скорость, повернуться к цели, проиграть клип.
/// Числа берёт из EnemyDef, характеристики (здоровье, броня, скорость бега и атаки) — из своего StatsComponent.
/// Цель получает через Setup. Классов героя не знает: цель — любой Node3D, её здоровье — дочерний HealthComponent.
/// Множители ступени сложности (шаг 11) принимает через SetDifficulty и вешает их модификаторами на свои характеристики.
/// </summary>
public partial class Enemy : CharacterBody3D
{
    /// <summary>Здоровье кончилось. Приходит один раз, до анимации смерти; узел удалится позже сам.</summary>
    [Signal] public delegate void DiedEventHandler();

    /// <summary>
    /// Враг просит создать count врагов из scene вокруг center в радиусе radius (призыв босса).
    /// Врагов создаёт тот, кто создал этого врага (заход): сам враг о заходе не знает. Без подписчика ничего не происходит.
    /// </summary>
    [Signal] public delegate void SummonRequestedEventHandler(PackedScene scene, int count, Vector3 center, float radius);

    // Как движение задано на этот кадр. Состояние выбирает его помощниками; по умолчанию враг стоит.
    private enum MoveMode
    {
        Stand,    // стоит на месте
        Navigate, // идёт по сетке: скорость сглажена обходом соседей, корпус поворачивается по ходу
        Direct,   // скорость задана напрямую (отброс, рывок), без обхода соседей
    }

    [Export] private EnemyDef _def = null!;

    [ExportGroup("Узлы")]
    [Export] private HealthComponent _health = null!;
    [Export] private StatsComponent _stats = null!;
    [Export] private HurtboxComponent _hurtbox = null!;
    [Export] private HitboxComponent _hitbox = null!;
    [Export] private NavigationAgent3D _agent = null!;
    [Export] private CollisionShape3D _bodyShape = null!;
    [Export] private EnemyStateMachine _stateMachine = null!;

    // Модели нет в базовой сцене enemy.tscn: её добавляет сцена конкретного врага.
    [Export] private Node3D? _model;
    [Export] private AnimationPlayer? _animationPlayer;

    /// <summary>Названия клипов в AnimationPlayer модели. По умолчанию — имена из паков KayKit.</summary>
    [ExportGroup("Анимации")]
    [Export] private StringName _idleAnimation = "Idle";
    [Export] private StringName _moveAnimation = "Running_A";
    [Export] private StringName _attackAnimation = "Unarmed_Melee_Attack_Punch_A";
    [Export] private StringName _hitAnimation = "Hit_A";
    [Export] private StringName _deathAnimation = "Death_C_Skeletons";

    /// <summary>Время перехода между клипами, с.</summary>
    [Export] private float _animationBlend = 0.15f;

    /// <summary>Вспышка — оформление, а не баланс, поэтому её числа здесь, а не в EnemyDef.</summary>
    [ExportGroup("Вспышка")]
    [Export] private Material? _flashMaterial;
    [Export] private float _flashDuration = 0.12f;

    /// <summary>Путь пересчитывается, когда точка назначения ушла от прошлой дальше этого, м.</summary>
    [ExportGroup("Навигация")]
    [Export] private float _repathDistance = 0.5f;

    private Node3D? _target;
    // Здоровье цели (её дочерний HealthComponent) и то, на чей Died враг подписан сейчас.
    private HealthComponent? _targetHealth;
    private HealthComponent? _subscribedHealth;

    private bool _isDead;

    // Множители ступени сложности (SetDifficulty) и источник их модификаторов: по нему они снимаются разом.
    // object — уникальный объект-метка: модификаторы сравнивают источник по ссылке, как указатели по адресу в C++.
    private float _healthMultiplier = 1f;
    private float _damageMultiplier = 1f;
    private readonly object _difficultySource = new();
    private bool _statsReady;

    // Автомат настроен (Setup вернул true). Без него враг стоит, а смерть и удары обходятся без состояний.
    private bool _machineReady;
    private float _flashLeft;
    private Vector3 _safeVelocity;
    // Точка, на которую последний раз запрошен путь. Пусто, пока путь не запрашивался (как std::optional в C++).
    private Vector3? _pathTarget;

    // Движение, заданное состоянием на текущий кадр.
    private MoveMode _moveMode;
    private Vector3 _desiredVelocity;

    // Меши модели, на которые ставится вспышка. Обычный массив C#: как std::vector, только длина фиксирована.
    private MeshInstance3D[] _meshes = System.Array.Empty<MeshInstance3D>();

    /// <summary>
    /// Данные врага; <c>null</c>, если EnemyDef не задан в сцене. Такой враг стоит на месте и не шлёт
    /// <see cref="Died"/>, поэтому тот, кто создаёт врагов (заход), может проверить это заранее.
    /// Верно сразу после <c>Instantiate()</c>, до добавления в дерево: экспортные поля к этому моменту уже заданы.
    /// Ресурс во время игры только читается, поэтому отдавать его наружу безопасно.
    /// У врага с наследником EnemyDef состояния берут свой тип приведением: <c>(ArcherDef)Enemy.Def!</c>.
    /// </summary>
    // Свойство только для чтения через `=>`: как const-геттер в C++, `const EnemyDef* Def() const { return _def; }`.
    public EnemyDef? Def => _def;

    /// <summary>Здоровье врага: для отладочных команд, полоски босса и всего, что слушает HealthChanged.</summary>
    public HealthComponent Health => _health;

    /// <summary>Характеристики врага. Рабочий блок появляется в _Ready (до него — нейтральный, все нули).</summary>
    public StatsComponent Stats => _stats;

    /// <summary>Зона ближнего удара врага. Урон в неё пишет _Ready из EnemyDef.AttackDamage.</summary>
    public HitboxComponent Hitbox => _hitbox;

    /// <summary>Конечный автомат врага: текущее состояние — StateMachine.Current.</summary>
    public EnemyStateMachine StateMachine => _stateMachine;

    /// <summary>Цель, заданная через Setup. Может быть удалённым узлом: живая ли она, говорит HasLiveTarget.</summary>
    public Node3D? Target => _target;

    /// <summary>Враг мёртв (здоровье кончилось). Мёртвый не бьёт, не двигается, не просит призыва.</summary>
    public bool IsDead => _isDead;

    /// <summary>
    /// Время врага, с: идёт в физических кадрах, пока он жив. По нему состояния отсчитывают паузы,
    /// которые переживают смену состояния (готовность атаки после оглушения).
    /// </summary>
    public float Clock { get; private set; }

    /// <summary>Откуда пришло последнее попадание (мировая позиция атакующего). Читает оглушение.</summary>
    public Vector3 LastHitSource { get; private set; }

    /// <summary>
    /// Цель есть и жива: узел не удалён, стоит в дереве, и его HealthComponent (если есть) не мёртв.
    /// Цель без HealthComponent считается живой, пока она в дереве.
    /// </summary>
    public bool HasLiveTarget
    {
        get
        {
            // IsInstanceValid ловит уже удалённый узел: в C# ссылка на него остаётся, но объект движка мёртв
            // (как висячий указатель в C++, только проверяемый).
            if (_target == null || !IsInstanceValid(_target) || !_target.IsInsideTree())
                return false;
            return _targetHealth == null || (IsInstanceValid(_targetHealth) && !_targetHealth.IsDead);
        }
    }

    /// <summary>Карта навигации врага прошла первую синхронизацию: до неё путь пуст.</summary>
    public bool IsNavigationReady => NavigationServer3D.MapGetIterationId(_agent.GetNavigationMap()) > 0;

    /// <summary>Скорость бега из характеристик, м/с. Отрицательная считается нулём.</summary>
    public float MoveSpeed => Mathf.Max(_stats.Block.Get(StatId.MoveSpeed), 0f);

    /// <summary>Скорость атаки из характеристик. Не положительная считается за 1, как у оружия героя.</summary>
    public float AttackSpeed
    {
        get
        {
            float value = _stats.Block.Get(StatId.AttackSpeed);
            return value > 0f ? value : 1f;
        }
    }

    /// <summary>
    /// Высота верха тела над корнем врага, м: верх формы столкновения тела (капсулы, коробки или цилиндра) с её сдвигом.
    /// Для интерфейса над головой (полоска здоровья, цифры урона): у каждого вида своя капсула, отдельного маркера
    /// в сценах врагов нет. Форма другого типа — только сдвиг формы по высоте.
    /// </summary>
    public float BodyTopHeight
    {
        get
        {
            if (_bodyShape == null)
                return 0f;
            // switch по типу с образцами — как цепочка dynamic_cast в C++, только короче.
            float halfHeight = _bodyShape.Shape switch
            {
                CapsuleShape3D capsule => capsule.Height / 2f,
                CylinderShape3D cylinder => cylinder.Height / 2f,
                BoxShape3D box => box.Size.Y / 2f,
                _ => 0f,
            };
            return _bodyShape.Position.Y + halfHeight;
        }
    }

    /// <summary>Множитель здоровья ступени сложности (<see cref="SetDifficulty"/>); по умолчанию 1.</summary>
    public float HealthMultiplier => _healthMultiplier;

    /// <summary>Множитель урона ступени сложности (<see cref="SetDifficulty"/>); по умолчанию 1.</summary>
    public float DamageMultiplier => _damageMultiplier;

    public StringName IdleAnimation => _idleAnimation;
    public StringName MoveAnimation => _moveAnimation;
    public StringName AttackAnimation => _attackAnimation;
    public StringName HitAnimation => _hitAnimation;
    public StringName DeathAnimation => _deathAnimation;

    /// <summary>
    /// Задаёт цель. Можно вызывать до и после добавления в дерево, в том числе повторно (смена цели).
    /// Враг подписывается на Died дочернего HealthComponent цели и при её смерти сразу уходит в покой.
    /// </summary>
    public void Setup(Node3D target)
    {
        UnsubscribeFromTarget();
        _target = target;
        _targetHealth = FindHealth(target);
        if (IsInsideTree())
            SubscribeToTarget();
    }

    /// <summary>
    /// Множители ступени сложности: здоровье и весь урон врага (ближний удар, рывок, удар по площади, стрелы).
    /// Вешаются модификаторами на характеристики врага с одним источником: здоровье — процентом к MaxHealth
    /// (<c>multiplier − 1</c>), урон — прибавкой к DamageBonus (<c>multiplier − 1</c>), которую формула урона
    /// умножает на итог удара. Весь урон врага идёт через зоны с AttackerStats = его StatsComponent, поэтому множитель
    /// доходит до каждой атаки без правки состояний. Звать до добавления в дерево (так делает заход): враг появится
    /// с полным умноженным здоровьем. После _Ready тоже можно: прежние множители снимаются, полное здоровье остаётся полным.
    /// Не положительное или бесконечное число — ошибка в журнале, множители не меняются.
    /// </summary>
    public void SetDifficulty(float healthMultiplier, float damageMultiplier)
    {
        if (!IsValidMultiplier(healthMultiplier) || !IsValidMultiplier(damageMultiplier))
        {
            GD.PushError($"{Name}: множители ступени {healthMultiplier}, {damageMultiplier} должны быть конечными "
                + "и больше нуля, пропущено.");
            return;
        }

        _healthMultiplier = healthMultiplier;
        _damageMultiplier = damageMultiplier;
        if (_statsReady)
            ApplyDifficulty();
    }

    public override void _EnterTree()
    {
        SubscribeToTarget();
    }

    public override void _ExitTree()
    {
        // Цель (герой) живёт дольше врага: подписку снимаем сами, иначе её Died позвал бы удалённого врага.
        UnsubscribeFromTarget();
    }

    public override void _Ready()
    {
        if (_def == null)
        {
            GD.PushError($"{Name}: не задан EnemyDef (_def). Базовая сцена enemy.tscn сама по себе не используется.");
            SetPhysicsProcess(false);
            return;
        }

        if (_def.StatRules == null)
        {
            GD.PushError($"{Name}: у EnemyDef {_def.Id} не задан StatRules. Враг стоит на месте.");
            SetPhysicsProcess(false);
            return;
        }

        // Дети уже прошли _Ready (порядок: сначала дети, потом родитель). Setup создаёт блок характеристик
        // и ставит HealthComponent полное здоровье по характеристике MaxHealth. Скорость бега и броня — из EnemyDef.
        _stats.Setup(_def.BuildStatRules(), _def.Strength, _def.Agility, _def.Intelligence, _def.Endurance);
        _statsReady = true;
        // Множители ступени — сразу после блока: рост MaxHealth прибавляется к текущему, здоровье остаётся полным.
        ApplyDifficulty();
        _hitbox.Damage = _def.AttackDamage;
        _agent.MaxSpeed = MoveSpeed;

        // Подписки на сигналы собственных детей: живут столько же, сколько враг, отписка не нужна.
        _stats.Block.Changed += OnStatChanged;
        _health.Died += OnHealthDied;
        _hurtbox.HitTaken += OnHitTaken;
        _agent.VelocityComputed += OnVelocityComputed;
        if (_animationPlayer != null)
            _animationPlayer.AnimationFinished += OnAnimationFinished;

        if (_model != null)
        {
            // FindChildren отдаёт массив движка Array<Node>, его копируем в C#-массив нужного типа.
            // owned: false — меши принадлежат вложенной сцене модели, а не сцене врага.
            Array<Node> found = _model.FindChildren("*", nameof(MeshInstance3D), recursive: true, owned: false);
            _meshes = new MeshInstance3D[found.Count];
            for (int i = 0; i < found.Count; i++)
                _meshes[i] = (MeshInstance3D)found[i];
        }

        _machineReady = _stateMachine != null && _stateMachine.Setup(this);
        if (!_machineReady)
        {
            GD.PushError($"{Name}: конечный автомат (_stateMachine) не задан или не настроен. Враг стоит на месте.");
            SetPhysicsProcess(false);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        UpdateFlash(dt);

        // Мёртвый не двигается: коллизия тела выключена, гравитация утянула бы его сквозь пол.
        if (_isDead)
            return;

        Clock += dt;

        // Состояние задаёт движение кадра помощниками; не задало — враг стоит.
        _moveMode = MoveMode.Stand;
        _desiredVelocity = Vector3.Zero;
        _stateMachine.PhysicsUpdate(delta);
        // Стоящий в погоне (в том числе в кадре входа в неё) уступает дорогу соседям: берёт безопасную скорость
        // обхода при нулевой желаемой. Без этого задний враг навсегда застревал за двумя бьющими.
        // `x is { P: true }` — «не null и P == true», как `x && x->P` в C++.
        if (_moveMode == MoveMode.Stand && _stateMachine.Current is { YieldsWhenStanding: true })
            _moveMode = MoveMode.Navigate;

        // Обход соседей (RVO): агент получает желаемую скорость, а безопасную присылает сигналом VelocityComputed.
        // Желаемую сообщаем в любом режиме: стоящий враг тоже препятствие, другие обходят его.
        _agent.Velocity = _desiredVelocity;
        Vector3 planar = _desiredVelocity;
        if (_moveMode == MoveMode.Navigate)
        {
            // Безопасная скорость приходит с опозданием на кадр: для бега это незаметно.
            planar = _safeVelocity;
            if (planar.LengthSquared() > 0.01f)
                TurnTowards(planar.Normalized(), dt);
        }

        // Вертикаль как у героя: на полу скорость по Y обнуляется, в воздухе копится гравитация.
        Vector3 velocity = planar;
        velocity.Y = IsOnFloor() ? 0f : Velocity.Y + GetGravity().Y * dt;
        Velocity = velocity;
        MoveAndSlide();
    }

    // ---------- Помощники для состояний ----------

    /// <summary>
    /// Идти в этом кадре к точке по навигационной сетке со скоростью speed (по умолчанию MoveSpeed),
    /// обходя соседей; корпус поворачивается по ходу. Путь пересчитывается, только когда точка сдвинулась
    /// дальше _repathDistance. Звать каждый кадр, пока нужно идти.
    /// </summary>
    public void NavigateTo(Vector3 point, float? speed = null)
    {
        // Своя последняя точка, а не _agent.TargetPosition: у агента она по умолчанию (0, 0, 0),
        // и цель рядом с началом координат никогда не получила бы путь.
        if (_pathTarget is not Vector3 last || last.DistanceTo(point) > _repathDistance)
        {
            _agent.TargetPosition = point;
            _pathTarget = point;
        }

        _moveMode = MoveMode.Navigate;
        Vector3 toNext = _agent.GetNextPathPosition() - GlobalPosition;
        toNext.Y = 0f;
        _desiredVelocity = toNext.LengthSquared() < 1e-4f ? Vector3.Zero : toNext.Normalized() * (speed ?? MoveSpeed);
    }

    /// <summary>
    /// Задать скорость по горизонтали на этот кадр напрямую, без сетки и обхода соседей (отброс, рывок).
    /// Корпус не поворачивается. Упрётся в стену — остановится (MoveAndSlide).
    /// </summary>
    public void SetPlanarVelocity(Vector3 velocity)
    {
        velocity.Y = 0f;
        _moveMode = MoveMode.Direct;
        _desiredVelocity = velocity;
    }

    /// <summary>Расстояние по горизонтали от центра врага до центра цели, м. Без живой цели — бесконечность.</summary>
    public float HorizontalDistanceToTarget()
    {
        if (!HasLiveTarget)
            return float.PositiveInfinity;
        return HorizontalDistanceTo(_target!.GlobalPosition);
    }

    /// <summary>Расстояние по горизонтали от центра врага до точки, м.</summary>
    public float HorizontalDistanceTo(Vector3 point)
    {
        Vector3 offset = point - GlobalPosition;
        offset.Y = 0f;
        return offset.Length();
    }

    /// <summary>Повернуться к цели на этот кадр со скоростью EnemyDef.TurnSpeed. Без живой цели — ничего.</summary>
    public void FaceTarget(float dt)
    {
        if (!HasLiveTarget)
            return;

        Vector3 toTarget = _target!.GlobalPosition - GlobalPosition;
        toTarget.Y = 0f;
        if (toTarget.LengthSquared() > 1e-4f)
            TurnTowards(toTarget.Normalized(), dt);
    }

    /// <summary>Повернуться к направлению (по горизонтали, длина 1) на этот кадр со скоростью EnemyDef.TurnSpeed.</summary>
    public void TurnTowards(Vector3 direction, float dt)
    {
        // Перед врага — локальная −Z (модель KayKit повёрнута в сцене на 180°), отсюда atan2(−x, −z).
        float targetYaw = Mathf.Atan2(-direction.X, -direction.Z);
        float yaw = Mathf.RotateToward(Rotation.Y, targetYaw, Mathf.DegToRad(_def.TurnSpeed) * dt);
        Rotation = new Vector3(0f, yaw, 0f);
    }

    /// <summary>
    /// Проиграть клип модели. Тот же клип, если уже идёт, продолжается; restart — начать его с начала.
    /// Клипа нет — ничего (враг без модели, опечатка в имени).
    /// </summary>
    public void PlayAnimation(StringName animationName, bool restart = false, float speed = 1f)
    {
        if (_animationPlayer == null || animationName.IsEmpty || !_animationPlayer.HasAnimation(animationName))
            return;

        // CurrentAnimation — обычная строка, а animationName — StringName движка: сравниваем строки.
        bool same = _animationPlayer.IsPlaying() && _animationPlayer.CurrentAnimation == animationName.ToString();
        _animationPlayer.Play(animationName, _animationBlend, speed);
        // Play того же клипа, который уже идёт, ничего не делает: удар и попадание начинаем с начала вручную.
        if (same && restart)
            _animationPlayer.Seek(0, update: true);
    }

    /// <summary>
    /// Положить узел в мир (снаряд, подсветка удара по площади): в текущую сцену дерева, а не во врага.
    /// Так он не двигается вместе с врагом и не пропадает, когда враг удалён после смерти.
    /// Тот же выбор родителя, что у Weapon.GetProjectileParent.
    /// </summary>
    public void AddToWorld(Node node)
    {
        // ?? — «если слева null, взять правое», цепочкой: как a ? a : (b ? b : c) в C++.
        Node parent = GetTree().CurrentScene ?? GetTree().Root;
        parent.AddChild(node, forceReadableName: true);
    }

    /// <summary>Попросить того, кто создал врага, создать count врагов из scene вокруг center (сигнал SummonRequested).</summary>
    public void RequestSummon(PackedScene scene, int count, Vector3 center, float radius)
    {
        if (_isDead || count <= 0)
            return;
        EmitSignalSummonRequested(scene, count, center, radius);
    }

    // ---------- Ступень сложности ----------

    private static bool IsValidMultiplier(float value) => value > 0f && float.IsFinite(value);

    // Снимает прежние модификаторы ступени и вешает новые. Множитель 1 модификатора не даёт: числа врага прежние.
    private void ApplyDifficulty()
    {
        // Batch — одна правка: подписчики Changed узнают об итоге один раз.
        _stats.Block.Batch(() =>
        {
            _stats.Block.RemoveBySource(_difficultySource);
            if (_healthMultiplier != 1f)
                _stats.Block.AddModifier(new Modifier(StatId.MaxHealth, ModifierKind.Percent, _healthMultiplier - 1f, _difficultySource));
            if (_damageMultiplier != 1f)
                _stats.Block.AddModifier(new Modifier(StatId.DamageBonus, ModifierKind.Flat, _damageMultiplier - 1f, _difficultySource));
        });
    }

    // ---------- Смерть ----------

    private void Die()
    {
        if (_isDead)
            return;
        _isDead = true;
        Velocity = Vector3.Zero;

        // Сначала то, что должно случиться при любой смерти, и только потом код состояний: исключение в Exit
        // состояния ветки не должно оставить живое тело и волну, ждущую Died.

        // Мёртвый больше не бьёт, не получает ударов и не толкается. Флаги физики — через SetDeferred:
        // смерть обычно приходит из обработчика сигнала зоны, где прямая запись запрещена.
        _hitbox.Deactivate();
        _hurtbox.SetDeferred(Area3D.PropertyName.Monitorable, false);
        _bodyShape.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
        // Труп не участвует в обходе соседей: живые проходят сквозь место, где он лежит.
        _agent.AvoidanceEnabled = false;

        // В группе enemies только живые: по ней пока никто не ищет. Счётчик волны идёт не по группе, а по Died.
        RemoveFromGroup(Groups.Enemies);

        // Без клипа смерти (или без автомата, который его ставит) ждать нечего: узел удаляется в конце кадра.
        // От клипа зависит только способ удаления, выход из состояния ниже идёт в любом случае.
        bool waitsForDeathClip = _machineReady
            && _animationPlayer != null && _animationPlayer.HasAnimation(_deathAnimation);
        if (!waitsForDeathClip)
            QueueFree();

        EmitSignalDied();

        if (!_machineReady)
            return;

        // Выход из текущего состояния убирает его следы (зоны прерванного удара, подсветка в мире),
        // вход в смерть ставит клип. try/catch — как catch (const std::exception&) в C++: ошибка в коде
        // состояния пишется в журнал, а враг всё равно удаляется, раз клип смерти мог не начаться.
        try
        {
            _stateMachine.HandleDeath();
        }
        catch (System.Exception e)
        {
            GD.PushError($"{Name}: исключение при переходе в смерть, враг удалён без клипа: {e}");
            QueueFree();
        }
    }

    // ---------- Цель ----------

    // Здоровье цели — её дочерний HealthComponent (первый по порядку). Ищем по типу, без классов героя.
    private static HealthComponent? FindHealth(Node3D target)
    {
        foreach (Node child in target.GetChildren())
        {
            if (child is HealthComponent health)
                return health;
        }
        return null;
    }

    private void SubscribeToTarget()
    {
        if (_subscribedHealth != null || _targetHealth == null || !IsInstanceValid(_targetHealth))
            return;

        _targetHealth.Died += OnTargetDied;
        _subscribedHealth = _targetHealth;
    }

    private void UnsubscribeFromTarget()
    {
        // Удалённый объект движка отписки не примет: проверяем, что он ещё жив.
        if (_subscribedHealth != null && IsInstanceValid(_subscribedHealth))
            _subscribedHealth.Died -= OnTargetDied;
        _subscribedHealth = null;
    }

    // ---------- Обработчики сигналов ----------

    private void OnHealthDied() => Die();

    private void OnTargetDied()
    {
        // Цель умерла посреди замаха или удара: атака обрывается, зона выключается, урона по телу нет.
        if (!_isDead && _machineReady)
            _stateMachine.HandleTargetLost();
    }

    private void OnStatChanged(StatId id)
    {
        if (id == StatId.MoveSpeed)
            _agent.MaxSpeed = MoveSpeed;
    }

    private void OnHitTaken(float damage, Vector3 sourcePosition)
    {
        StartFlash();

        // HitTaken приходит после Died: смертельный удар отброса не даёт, враг уже мёртв.
        if (_isDead || !_machineReady)
            return;

        LastHitSource = sourcePosition;
        _stateMachine.HandleHit();
    }

    private void OnVelocityComputed(Vector3 safeVelocity)
    {
        safeVelocity.Y = 0f;
        _safeVelocity = safeVelocity;
    }

    private void OnAnimationFinished(StringName animationName)
    {
        if (_isDead && animationName == _deathAnimation)
            QueueFree();
    }

    // ---------- Вспышка ----------

    private void StartFlash()
    {
        if (_flashMaterial == null || _meshes.Length == 0)
            return;

        // Общий материал не меняется: он только ставится поверх мешей и снимается.
        foreach (MeshInstance3D mesh in _meshes)
            mesh.MaterialOverlay = _flashMaterial;
        _flashLeft = _flashDuration;
    }

    private void UpdateFlash(float dt)
    {
        if (_flashLeft <= 0f)
            return;

        _flashLeft -= dt;
        if (_flashLeft > 0f)
            return;

        foreach (MeshInstance3D mesh in _meshes)
            mesh.MaterialOverlay = null;
    }
}
