using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Оружие ближнего боя: замах, короткое окно, когда зона атаки включена, и задержка между ударами.
/// Бьёт вперёд по локальной −Z владельца, точку прицела не смотрит.
/// Тайминги берёт из MeleeWeaponDef, задержка между ударами — 1 / WeaponDef.AttackSpeed.
/// Все тайминги заданы для скорости атаки 1 и делятся на Weapon.AttackSpeed.
/// Ширину и глубину зоны удара можно увеличить множителями ArcScale и RangeScale (способность «широкий замах»).
/// Дальняя грань зоны — на <see cref="Weapon.Range"/> (WeaponDef.Range) от владельца: ближний край и ширина
/// коробки — из сцены, глубина — по дальности оружия (меч 1,9 м — как в сцене, топор 2,1 м — на 0,2 м дальше).
/// </summary>
// : Weapon — наследование, как public-наследование в C++; override ниже реализует виртуальные члены базы.
public partial class MeleeWeapon : Weapon
{
    /// <summary>Удар пошёл: замах кончился, зона атаки включена. Прерванный раньше замах его не даёт.</summary>
    [Signal] public delegate void SwingReleasedEventHandler();

    /// <summary>Поставлен круговой удар (<see cref="PlaceCircularStrike"/>), до первых попаданий.</summary>
    [Signal] public delegate void StrikePlacedEventHandler(AreaStrike strike);

    // Допуск сравнения времени, с, как RangedWeapon.TimeEpsilon: сумма float-шагов delta не попадает в границу точно,
    // и без допуска цикл 0,6 с при скорости 0,8 длился 46 кадров вместо 45.
    private const float TimeEpsilon = 1e-4f;

    [Export] private HitboxComponent _hitbox = null!;

    /// <summary>
    /// Форма зоны атаки (коробка): ширина — дуга замаха, глубина — дальность. Через неё действуют ArcScale и RangeScale.
    /// Не задана — множители не действуют.
    /// </summary>
    [Export] private CollisionShape3D? _hitShape;

    // Тайминги из MeleeWeaponDef, с. Пишет Setup.
    private float _windupTime;
    private float _activeTime;
    private float _swingDuration;
    private float _cooldown;

    // Время от начала текущего замаха; отрицательное — замаха нет.
    private float _swingElapsed = -1f;
    private float _cooldownLeft;
    private bool _hitboxActivated;
    private bool _hitboxOn;

    // Коробка зоны из сцены и её место. Ресурс формы общий для всех экземпляров сцены (два меча в слотах героя),
    // поэтому он не меняется: при множителях не 1 у оружия своя коробка _ownBox.
    private BoxShape3D? _baseBox;
    private Vector3 _baseShapePosition;
    private BoxShape3D? _ownBox;
    private float _arcScale = 1f;
    private float _rangeScale = 1f;

    private bool _alwaysCritical;

    /// <summary>Каждый удар этого оружия критический при любом шансе. Действует сразу, и на уже начатый замах.</summary>
    public bool AlwaysCritical
    {
        get => _alwaysCritical;
        set
        {
            _alwaysCritical = value;
            _hitbox.AlwaysCritical = value;
        }
    }

    /// <summary>Идёт замах. Задержка после замаха — «не готов», но не «занят».</summary>
    public override bool IsBusy => _swingElapsed >= 0f;

    /// <summary>Видимое действие — замах: MeleeWeaponDef.SwingDuration.</summary>
    public override float ActionDuration => _swingDuration;

    /// <summary>
    /// Множитель дуги замаха: ширина зоны атаки. 1 — как в сцене; не положительное считается за 1.
    /// Ставит способность (широкий замах, шаг 8); действует с начала следующего удара.
    /// </summary>
    public float ArcScale
    {
        get => _arcScale;
        set => _arcScale = value > 0f ? value : 1f;
    }

    /// <summary>
    /// Множитель дальности удара: глубина зоны атаки вперёд, ближний край остаётся на месте. 1 — по дальности оружия;
    /// не положительное считается за 1. Действует с начала следующего удара.
    /// </summary>
    public float RangeScale
    {
        get => _rangeScale;
        set => _rangeScale = value > 0f ? value : 1f;
    }

    /// <summary>Размер зоны атаки последнего удара (ширина, высота, глубина), м. Для проверок.</summary>
    public Vector3 SwingSize => _hitShape?.Shape is BoxShape3D box ? box.Size : Vector3.Zero;

    public override void _Ready()
    {
        base._Ready();
        // Зона атаки — дочерний узел и живёт столько же: отписка не нужна.
        _hitbox.HitLanded += RelayHit;
        // Генератор крита — один на оружие; зерно задаётся через SetCritSeed оружия, а не _critSeed зоны.
        _hitbox.SetCritRandom(CritRandom);

        if (_hitShape?.Shape is BoxShape3D box)
        {
            _baseBox = box;
            _baseShapePosition = _hitShape.Position;
        }
    }

    public override void Setup(WeaponDef def)
    {
        base.Setup(def);

        // Проверка типа с объявлением переменной: как dynamic_cast с проверкой на nullptr в C++.
        if (def is not MeleeWeaponDef melee)
        {
            GD.PushError($"{Name}: оружию ближнего боя нужен MeleeWeaponDef, а задан {def.GetType().Name} ({def.Id}).");
            return;
        }

        _windupTime = melee.WindupTime;
        _activeTime = melee.ActiveTime;
        _swingDuration = melee.SwingDuration;
        _cooldown = melee.AttackSpeed > 0f ? 1f / melee.AttackSpeed : 0f;

        // Замах кончается через SwingDuration и выключает зону: окно за его пределами молча урежется или не наступит.
        if (_windupTime + _activeTime > _swingDuration)
            GD.PushWarning($"{Name}: окно зоны атаки ({_windupTime} + {_activeTime} с) выходит за замах ({_swingDuration} с) в {melee.Id}, удар урежется или не пройдёт.");
    }

    /// <summary>
    /// Начинает замах вперёд по взгляду владельца; точку прицела не смотрит.
    /// Возвращает false во время замаха, до конца задержки и у выключенного оружия.
    /// </summary>
    public override bool TryAttack(in WeaponAim aim)
    {
        if (!Enabled || IsBusy || _cooldownLeft > 0f)
            return false;

        // Числа оружия переходят в зону атаки в начале каждого удара: так действует урон, записанный после Setup,
        // и новый владелец.
        _hitbox.Damage = Damage;
        _hitbox.WeaponType = Def?.Type ?? _hitbox.WeaponType;
        _hitbox.AttackerStats = Wielder;
        _hitbox.CollisionMask = TargetHurtboxMask;
        ApplySwingShape();

        _swingElapsed = 0f;
        _cooldownLeft = _cooldown;
        _hitboxActivated = false;
        EmitSignalAttackStarted();
        return true;
    }

    protected override void OnCritRandomChanged()
    {
        // До готовности сцены ссылки на зону может не быть: тогда генератор отдаст _Ready.
        if (_hitbox != null)
            _hitbox.SetCritRandom(CritRandom);
    }

    /// <summary>Прерывает замах: выключает зону атаки и шлёт AttackEnded. Задержка до следующего удара не сбрасывается.</summary>
    public override void Cancel()
    {
        if (!IsBusy)
            return;

        EndSwing();
    }

    // Таймеры ведутся здесь по delta, а не через SceneTreeTimer или Tween: так ход удара зависит
    // только от числа физических кадров и одинаков в игре и в проверке без окна.
    // Время замаха и задержки идёт в «секундах при скорости 1»: delta умножается на скорость атаки.
    // Это то же, что делить все тайминги на AttackSpeed, но смена скорости посреди замаха не даёт скачка.
    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta * AttackSpeed;

        if (_cooldownLeft > 0f)
        {
            _cooldownLeft -= dt;
            if (_cooldownLeft < TimeEpsilon)
                _cooldownLeft = 0f;
        }

        if (!IsBusy)
            return;

        _swingElapsed += dt;

        if (!_hitboxActivated && _swingElapsed + TimeEpsilon >= _windupTime)
        {
            _hitbox.Activate();
            _hitboxActivated = true;
            _hitboxOn = true;
            EmitSignalSwingReleased();
        }

        if (_hitboxOn && _swingElapsed + TimeEpsilon >= _windupTime + _activeTime)
        {
            _hitbox.Deactivate();
            _hitboxOn = false;
        }

        if (_swingElapsed + TimeEpsilon >= _swingDuration)
            EndSwing();
    }

    /// <summary>
    /// Ставит вокруг оружия удар по кругу этим же оружием (талант «Круговой удар»): урон Damage ×
    /// <paramref name="damageFactor"/>, тип, характеристики и генератор крита свои. Попадания приходят в HitLanded
    /// оружия, как у обычного удара. Замах и задержку не трогает.
    /// </summary>
    public AreaStrike PlaceCircularStrike(PackedScene scene, float radius, float damageFactor)
    {
        var strike = scene.Instantiate<AreaStrike>();
        GetProjectileParent().AddChild(strike);
        // Удар может пережить оружие: связь движковая, как у снаряда (см. Weapon.SpawnExtraProjectile).
        strike.Connect(AreaStrike.SignalName.Hit, Callable.From<HurtboxComponent, float, bool>(RelayHit));
        strike.Launch(new AreaStrikeLaunch
        {
            Position = GlobalPosition,
            Radius = radius,
            Damage = Damage * damageFactor,
            WeaponType = Def?.Type,
            TargetHurtboxMask = TargetHurtboxMask,
            AttackerStats = Wielder,
            CritRandom = CritRandom,
            AlwaysCritical = AlwaysCritical,
        });
        EmitSignalStrikePlaced(strike);
        return strike;
    }

    // Форма зоны под дальность оружия и текущие ArcScale и RangeScale. Зона в этот момент выключена: включится после замаха.
    private void ApplySwingShape()
    {
        if (_hitShape == null || _baseBox == null)
            return;

        Vector3 size = _baseBox.Size;
        // Перед — локальная −Z: ближний край коробки (больший Z) остаётся на месте, дальний уходит вперёд.
        float nearZ = _baseShapePosition.Z + size.Z * 0.5f;
        // Глубина без множителя — от ближнего края до Range. Дальность не дальше ближнего края (или 0 у оружия
        // без Setup) — глубина как в сцене.
        float baseDepth = Range > -nearZ ? Range + nearZ : size.Z;
        float depth = baseDepth * _rangeScale;
        if (Mathf.IsEqualApprox(_arcScale, 1f) && Mathf.IsEqualApprox(depth, size.Z))
        {
            _hitShape.Shape = _baseBox;
            _hitShape.Position = _baseShapePosition;
            return;
        }

        // ??= — «создать, если null», как if (!p) p = new ... в C++.
        _ownBox ??= new BoxShape3D();
        _ownBox.Size = new Vector3(size.X * _arcScale, size.Y, depth);
        _hitShape.Position = new Vector3(_baseShapePosition.X, _baseShapePosition.Y, nearZ - depth * 0.5f);
        _hitShape.Shape = _ownBox;
    }

    private void EndSwing()
    {
        if (_hitboxOn)
        {
            _hitbox.Deactivate();
            _hitboxOn = false;
        }
        _swingElapsed = -1f;
        EmitSignalAttackEnded();
    }
}
