using Game.Core.Stats;
using Game.Shared;
using Godot;
using Godot.Collections;

namespace Game.Enemies;

/// <summary>
/// Враг ближнего боя: идёт к цели по навигационной сетке, бьёт вблизи с замахом,
/// отлетает и вспыхивает от попадания, умирает с анимацией и удаляет себя.
/// Числа берёт из EnemyDef, характеристики (здоровье, броня, скорость бега и атаки) — из своего StatsComponent.
/// Цель получает через Setup. Классов героя не знает: цель — любой Node3D.
/// </summary>
public partial class Enemy : CharacterBody3D
{
    /// <summary>Здоровье кончилось. Приходит один раз, до анимации смерти; узел удалится позже сам.</summary>
    [Signal] public delegate void DiedEventHandler();

    // Состояния «в лоб»: enum и switch. Общий конечный автомат появится на шаге 7.
    private enum State
    {
        Idle,    // цели нет или навигация ещё не готова
        Chase,   // бежит к цели
        Attack,  // замах, окно удара, пауза после удара
        HitStun, // отлетает после попадания
        Dead,    // играет анимацию смерти
    }

    private enum AttackPhase { Windup, Active, Recovery }

    [Export] private EnemyDef _def = null!;

    [ExportGroup("Узлы")]
    [Export] private HealthComponent _health = null!;
    [Export] private StatsComponent _stats = null!;
    [Export] private HurtboxComponent _hurtbox = null!;
    [Export] private HitboxComponent _hitbox = null!;
    [Export] private NavigationAgent3D _agent = null!;
    [Export] private CollisionShape3D _bodyShape = null!;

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

    /// <summary>Путь пересчитывается, когда цель ушла от прошлой точки назначения дальше этого, м.</summary>
    [ExportGroup("Навигация")]
    [Export] private float _repathDistance = 0.5f;

    private Node3D? _target;
    private State _state = State.Idle;
    private AttackPhase _attackPhase;
    private float _stateTime;
    // Отсчёт до следующего возможного удара. Идёт и во время оглушения, поэтому прерванный удар не ускоряет следующий.
    private float _attackCooldownLeft;
    private float _flashLeft;
    private Vector3 _knockbackVelocity;
    private Vector3 _safeVelocity;
    // Точка, на которую последний раз запрошен путь. Пусто, пока путь не запрашивался (как std::optional в C++).
    private Vector3? _pathTarget;

    // Меши модели, на которые ставится вспышка. Обычный массив C#: как std::vector, только длина фиксирована.
    private MeshInstance3D[] _meshes = System.Array.Empty<MeshInstance3D>();

    /// <summary>
    /// Данные врага; <c>null</c>, если EnemyDef не задан в сцене. Такой враг стоит на месте и не шлёт
    /// <see cref="Died"/>, поэтому тот, кто создаёт врагов (заход), может проверить это заранее.
    /// Верно сразу после <c>Instantiate()</c>, до добавления в дерево: экспортные поля к этому моменту уже заданы.
    /// Ресурс во время игры только читается, поэтому отдавать его наружу безопасно.
    /// </summary>
    // Свойство только для чтения через `=>`: как const-геттер в C++, `const EnemyDef* Def() const { return _def; }`.
    public EnemyDef? Def => _def;

    /// <summary>Здоровье врага: для отладочных команд и всего, что слушает HealthChanged.</summary>
    public HealthComponent Health => _health;

    /// <summary>Характеристики врага. Рабочий блок появляется в _Ready (до него — нейтральный, все нули).</summary>
    public StatsComponent Stats => _stats;

    /// <summary>
    /// Задаёт цель. Можно вызывать до и после добавления в дерево.
    /// Если цель удалена из игры, враг стоит на месте.
    /// </summary>
    public void Setup(Node3D target)
    {
        _target = target;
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
        // и ставит HealthComponent полное здоровье по характеристике MaxHealth.
        _stats.Setup(_def.StatRules.ToSpec(), _def.Strength, _def.Agility, _def.Intelligence, _def.Endurance);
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

        EnterIdle();
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        UpdateFlash(dt);

        // Мёртвый не двигается: коллизия тела выключена, гравитация утянула бы его сквозь пол.
        if (_state == State.Dead)
            return;

        _stateTime += dt;
        _attackCooldownLeft -= dt;

        Vector3 planar = _state switch
        {
            State.Idle => ProcessIdle(),
            State.Chase => ProcessChase(),
            State.Attack => ProcessAttack(dt),
            State.HitStun => ProcessHitStun(),
            _ => Vector3.Zero,
        };

        // Обход соседей (RVO): агент получает желаемую скорость, а безопасную присылает сигналом VelocityComputed.
        // Желаемую сообщаем в любом состоянии: стоящий враг тоже препятствие, другие обходят его.
        _agent.Velocity = planar;
        if (_state == State.Chase)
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

    // ---------- Состояния ----------

    private void EnterIdle()
    {
        _state = State.Idle;
        _stateTime = 0f;
        PlayAnimation(_idleAnimation);
    }

    private Vector3 ProcessIdle()
    {
        if (HasTarget() && IsNavigationReady())
            EnterChase();
        return Vector3.Zero;
    }

    private void EnterChase()
    {
        _state = State.Chase;
        _stateTime = 0f;
        PlayAnimation(_moveAnimation);
    }

    private Vector3 ProcessChase()
    {
        if (!HasTarget())
        {
            EnterIdle();
            return Vector3.Zero;
        }

        Vector3 targetPosition = _target!.GlobalPosition;
        if (HorizontalDistanceTo(targetPosition) <= _def.AttackRange && _attackCooldownLeft <= 0f)
        {
            EnterAttack();
            return Vector3.Zero;
        }

        // Своя последняя точка, а не _agent.TargetPosition: у агента она по умолчанию (0, 0, 0),
        // и цель рядом с началом координат никогда не получила бы путь.
        if (_pathTarget is not Vector3 last || last.DistanceTo(targetPosition) > _repathDistance)
        {
            _agent.TargetPosition = targetPosition;
            _pathTarget = targetPosition;
        }

        Vector3 toNext = _agent.GetNextPathPosition() - GlobalPosition;
        toNext.Y = 0f;
        if (toNext.LengthSquared() < 1e-4f)
            return Vector3.Zero;

        return toNext.Normalized() * MoveSpeed;
    }

    private void EnterAttack()
    {
        _state = State.Attack;
        _attackPhase = AttackPhase.Windup;
        _stateTime = 0f;
        PlayAnimation(_attackAnimation, restart: true, speed: AttackSpeed);
    }

    private Vector3 ProcessAttack(float dt)
    {
        // Во время замаха враг доворачивается к цели, дальше удар идёт туда, куда начат.
        if (_attackPhase == AttackPhase.Windup && HasTarget())
        {
            Vector3 toTarget = _target!.GlobalPosition - GlobalPosition;
            toTarget.Y = 0f;
            if (toTarget.LengthSquared() > 1e-4f)
                TurnTowards(toTarget.Normalized(), dt);
        }

        // Тайминги из EnemyDef заданы для скорости атаки 1: быстрее атака — короче замах, окно и пауза.
        float attackSpeed = AttackSpeed;
        switch (_attackPhase)
        {
            case AttackPhase.Windup when _stateTime >= _def.AttackWindup / attackSpeed:
                _hitbox.Activate();
                _attackPhase = AttackPhase.Active;
                _stateTime = 0f;
                _attackCooldownLeft = (_def.AttackActiveTime + _def.AttackCooldown) / attackSpeed;
                break;

            case AttackPhase.Active when _stateTime >= _def.AttackActiveTime / attackSpeed:
                _hitbox.Deactivate();
                _attackPhase = AttackPhase.Recovery;
                _stateTime = 0f;
                break;

            case AttackPhase.Recovery when _attackCooldownLeft <= 0f:
                // Пауза кончилась: снова оценить обстановку. В Chase враг сразу ударит, если цель рядом.
                EnterChase();
                break;
        }

        return Vector3.Zero;
    }

    private void EnterHitStun(Vector3 sourcePosition)
    {
        // Попадание прерывает удар на любой фазе.
        _hitbox.Deactivate();

        Vector3 away = GlobalPosition - sourcePosition;
        away.Y = 0f;
        // Источник ровно в центре врага: отлетаем назад относительно взгляда (перед — локальная −Z).
        Vector3 direction = away.LengthSquared() > 1e-4f ? away.Normalized() : GlobalBasis.Z;
        _knockbackVelocity = direction * _def.KnockbackSpeed;

        _state = State.HitStun;
        _stateTime = 0f;
        PlayAnimation(_hitAnimation, restart: true);
    }

    private Vector3 ProcessHitStun()
    {
        if (_stateTime >= _def.HitStunDuration)
        {
            EnterChase();
            return Vector3.Zero;
        }

        // Скорость отброса линейно спадает к концу оглушения.
        return _knockbackVelocity * (1f - _stateTime / _def.HitStunDuration);
    }

    private void EnterDead()
    {
        _state = State.Dead;
        Velocity = Vector3.Zero;

        // Мёртвый больше не бьёт, не получает ударов и не толкается. Флаги физики — через SetDeferred:
        // смерть обычно приходит из обработчика сигнала зоны, где прямая запись запрещена.
        _hitbox.Deactivate();
        _hurtbox.SetDeferred(Area3D.PropertyName.Monitorable, false);
        _bodyShape.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
        // Труп не участвует в обходе соседей: живые проходят сквозь место, где он лежит.
        _agent.AvoidanceEnabled = false;

        // В группе enemies только живые: по ней пока никто не ищет. Счётчик волны идёт не по группе, а по Died.
        RemoveFromGroup(Groups.Enemies);

        if (_animationPlayer != null && _animationPlayer.HasAnimation(_deathAnimation))
            PlayAnimation(_deathAnimation, restart: true);
        else
            QueueFree();

        EmitSignalDied();
    }

    // ---------- Обработчики сигналов ----------

    private void OnHealthDied() => EnterDead();

    private void OnStatChanged(StatId id)
    {
        if (id == StatId.MoveSpeed)
            _agent.MaxSpeed = MoveSpeed;
    }

    private void OnHitTaken(float damage, Vector3 sourcePosition)
    {
        StartFlash();

        // HitTaken приходит после Died: смертельный удар отброса не даёт, враг уже в состоянии Dead.
        if (_state != State.Dead)
            EnterHitStun(sourcePosition);
    }

    private void OnVelocityComputed(Vector3 safeVelocity)
    {
        safeVelocity.Y = 0f;
        _safeVelocity = safeVelocity;
    }

    private void OnAnimationFinished(StringName animationName)
    {
        if (_state == State.Dead && animationName == _deathAnimation)
            QueueFree();
    }

    // ---------- Вспомогательное ----------

    // Скорость бега из характеристик, м/с. Отрицательная считается нулём.
    private float MoveSpeed => Mathf.Max(_stats.Block.Get(StatId.MoveSpeed), 0f);

    // Скорость атаки из характеристик. Не положительная считается за 1, как у MeleeWeapon.
    private float AttackSpeed
    {
        get
        {
            float value = _stats.Block.Get(StatId.AttackSpeed);
            return value > 0f ? value : 1f;
        }
    }

    private bool HasTarget()
    {
        // IsInstanceValid ловит уже удалённый узел: в C# ссылка на него остаётся, но объект движка мёртв
        // (как висячий указатель в C++, только проверяемый).
        return _target != null && IsInstanceValid(_target) && _target.IsInsideTree();
    }

    private bool IsNavigationReady()
    {
        // Пока карта навигации ни разу не синхронизирована, путь пуст: ждём первый кадр синхронизации.
        return NavigationServer3D.MapGetIterationId(_agent.GetNavigationMap()) > 0;
    }

    private float HorizontalDistanceTo(Vector3 point)
    {
        Vector3 offset = point - GlobalPosition;
        offset.Y = 0f;
        return offset.Length();
    }

    private void TurnTowards(Vector3 direction, float dt)
    {
        // Перед врага — локальная −Z (модель KayKit повёрнута в сцене на 180°), отсюда atan2(−x, −z).
        float targetYaw = Mathf.Atan2(-direction.X, -direction.Z);
        float yaw = Mathf.RotateToward(Rotation.Y, targetYaw, Mathf.DegToRad(_def.TurnSpeed) * dt);
        Rotation = new Vector3(0f, yaw, 0f);
    }

    private void PlayAnimation(StringName animationName, bool restart = false, float speed = 1f)
    {
        if (_animationPlayer == null || !_animationPlayer.HasAnimation(animationName))
            return;

        // CurrentAnimation — обычная строка, а animationName — StringName движка: сравниваем строки.
        bool same = _animationPlayer.IsPlaying() && _animationPlayer.CurrentAnimation == animationName.ToString();
        _animationPlayer.Play(animationName, _animationBlend, speed);
        // Play того же клипа, который уже идёт, ничего не делает: удар и попадание начинаем с начала вручную.
        if (same && restart)
            _animationPlayer.Seek(0, update: true);
    }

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
