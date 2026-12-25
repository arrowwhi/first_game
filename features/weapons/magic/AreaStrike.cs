using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Удар по площади: круг-предупреждение на полу, через задержку один удар по всем целям в радиусе,
/// короткая вспышка и удаление. Бьёт дочерней зоной атаки без ограничения числа целей; урон считает её формула.
/// Живёт сам по себе в мире (Weapon.GetProjectileParent): если оружие удалят до срабатывания, удар всё равно
/// сработает, только HitLanded оружия не придёт. Запускается методом Launch после добавления в дерево.
/// </summary>
public partial class AreaStrike : Node3D
{
    /// <summary>Урон нанесён цели. Приходит на каждую задетую цель.</summary>
    [Signal] public delegate void HitEventHandler(HurtboxComponent target, float damage, bool isCritical);

    /// <summary>Задержка вышла: зона атаки включена, предупреждение сменилось вспышкой.</summary>
    [Signal] public delegate void StruckEventHandler();

    [Export] private HitboxComponent _hitbox = null!;

    /// <summary>Форма зоны атаки: Launch заменяет её цилиндром радиуса удара.</summary>
    [Export] private CollisionShape3D _hitShape = null!;

    /// <summary>Круг-предупреждение радиуса 1 м: Launch растягивает его до радиуса удара.</summary>
    [Export] private Node3D _warning = null!;

    /// <summary>Заполнение круга: растёт от центра до края за время задержки.</summary>
    [Export] private Node3D _warningFill = null!;

    /// <summary>Вспышка радиуса 1 м: видна после удара и тает за _flashTime.</summary>
    [Export] private GeometryInstance3D _flash = null!;

    /// <summary>Высота цилиндра зоны атаки от пола, м: должна накрывать зоны получения урона целей.</summary>
    [Export] private float _hitHeight = 3f;

    /// <summary>Сколько зона атаки остаётся включённой после задержки, с. Удар по каждой цели один.</summary>
    [Export] private float _activeTime = 0.1f;

    /// <summary>Сколько видна вспышка, с.</summary>
    [Export] private float _flashTime = 0.3f;

    private float _radius;
    private float _delay;
    private float _elapsed;
    private bool _launched;
    private bool _struck;
    private bool _hitboxOn;

    /// <summary>Радиус удара, м.</summary>
    public float Radius => _radius;

    /// <summary>Задержка до урона, с.</summary>
    public float Delay => _delay;

    /// <summary>Задержка вышла и удар нанесён (или идёт).</summary>
    public bool HasStruck => _struck;

    /// <summary>Видно ли предупреждение на полу.</summary>
    public bool IsWarningVisible => _warning.Visible;

    public override void _Ready()
    {
        // Зона — дочерний узел и живёт столько же: отписка не нужна.
        _hitbox.HitLanded += OnHitLanded;
        // Без ограничения: удар задевает всех в радиусе.
        _hitbox.MaxTargets = 0;
        _flash.Visible = false;
        SetPhysicsProcess(false);
    }

    /// <summary>
    /// Ставит удар в точку, растягивает зону и круг до радиуса, передаёт числа урона в зону атаки
    /// и запускает отсчёт задержки. Звать после добавления в дерево и один раз.
    /// </summary>
    public void Launch(AreaStrikeLaunch launch)
    {
        if (!IsInsideTree())
        {
            GD.PushError($"{Name}: Launch до добавления в дерево. Сначала AddChild, потом Launch.");
            return;
        }
        if (_launched)
        {
            GD.PushError($"{Name}: повторный Launch, удар уже поставлен.");
            return;
        }

        _launched = true;
        _radius = Mathf.Max(launch.Radius, 0.01f);
        _delay = Mathf.Max(launch.Delay, 0f);
        GlobalPosition = launch.Position;
        // Поворот родителя удару не нужен: круг лежит на полу.
        GlobalBasis = Basis.Identity;

        // Своя форма на каждый удар: ресурс формы из сцены общий для всех экземпляров, менять его нельзя.
        _hitShape.Shape = new CylinderShape3D { Radius = _radius, Height = _hitHeight };
        _hitShape.Position = Vector3.Up * (_hitHeight * 0.5f);

        _warning.Scale = new Vector3(_radius, 1f, _radius);
        _warningFill.Scale = new Vector3(0.01f, 1f, 0.01f);
        _flash.Scale = new Vector3(_radius, 1f, _radius);

        _hitbox.Damage = launch.Damage;
        if (launch.WeaponType is { } weaponType)
            _hitbox.WeaponType = weaponType;
        _hitbox.AttackerStats = launch.AttackerStats;
        if (launch.CritRandom != null)
            _hitbox.SetCritRandom(launch.CritRandom);
        _hitbox.AlwaysCritical = launch.AlwaysCritical;
        _hitbox.CollisionMask = launch.TargetHurtboxMask;

        SetPhysicsProcess(true);
    }

    // Отсчёт по delta в физическом кадре, как у оружия: ход удара зависит только от числа кадров.
    public override void _PhysicsProcess(double delta)
    {
        _elapsed += (float)delta;

        if (!_struck)
        {
            float fill = _delay > 0f ? Mathf.Clamp(_elapsed / _delay, 0.01f, 1f) : 1f;
            _warningFill.Scale = new Vector3(_radius * fill, 1f, _radius * fill);
            if (_elapsed < _delay)
                return;
            Strike();
        }

        float since = _elapsed - _delay;
        if (_hitboxOn && since >= _activeTime)
        {
            _hitbox.Deactivate();
            _hitboxOn = false;
        }

        // Вспышка тает: Transparency узла — своя у каждого экземпляра, общий материал не меняется.
        _flash.Transparency = _flashTime > 0f ? Mathf.Clamp(since / _flashTime, 0f, 1f) : 1f;

        if (since >= Mathf.Max(_activeTime, _flashTime))
        {
            SetPhysicsProcess(false);
            QueueFree();
        }
    }

    private void Strike()
    {
        _struck = true;
        _warning.Visible = false;
        _warningFill.Visible = false;
        _flash.Visible = true;
        _flash.Transparency = 0f;
        // Урон приходит на ближайших шагах физики: зона включается и видит всех, кто в ней.
        _hitbox.Activate();
        _hitboxOn = true;
        EmitSignalStruck();
    }

    private void OnHitLanded(HurtboxComponent target, float damage, bool isCritical)
    {
        EmitSignalHit(target, damage, isCritical);
    }
}
