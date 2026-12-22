using System.Text;
using Game.Core.Combat;
using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Тестовая сцена снаряда: стрелок с зоной получения урона героя, мишени врагов, стена.
/// Клавиши: 1 — выстрел в мишень, 2 — в стену (за ней мишень), 3 — мимо всего, 4 — «вражеский» выстрел в стрелка,
/// 5 — выстрел в мишень через оружие стрелка (Weapon.SpawnProjectile).
/// Открытые методы — для проверки без окна. В игру не входит.
/// </summary>
public partial class ProjectileTest : Node3D
{
    [Export] private PackedScene _projectileScene = null!;

    /// <summary>Точка выстрела: внутри зоны получения урона стрелка, чтобы видеть, что свой снаряд его не задевает.</summary>
    [Export] private Node3D _muzzle = null!;

    [Export] private StatsComponent _shooterStats = null!;
    [Export] private HealthComponent _shooterHealth = null!;
    [Export] private StatRulesDef _shooterRules = null!;

    /// <summary>Ловкость стрелка: от неё RangedPower (усиление урона снаряда).</summary>
    [Export] private float _shooterAgility = 10f;

    [Export] private StatRulesDef _targetRules = null!;

    /// <summary>
    /// Здоровье и характеристики мишеней, в одном порядке: A, B, C (буквы подписаны над мишенями).
    /// У каждой мишени ещё зона получения урона на слое EnemyHurtbox.
    /// </summary>
    [Export] private Godot.Collections.Array<HealthComponent> _targetHealth = new();
    [Export] private Godot.Collections.Array<StatsComponent> _targetStats = new();

    /// <summary>Куда стреляет клавиша 1.</summary>
    [Export] private Node3D _aimTarget = null!;

    /// <summary>Точка на стене, куда стреляет клавиша 2.</summary>
    [Export] private Node3D _wallPoint = null!;

    /// <summary>Откуда стреляет клавиша 4: «враг» бьёт стрелка, пролетая через мишени.</summary>
    [Export] private Node3D _enemyMuzzle = null!;

    [Export] private Label _info = null!;

    /// <summary>Оружие стрелка: стреляет снарядами через Weapon.SpawnProjectile.</summary>
    [Export] private ProjectileTestWeapon _weapon = null!;

    [Export] private float _damage = 15f;
    [Export] private float _speed = 20f;
    [Export] private float _range = 15f;

    /// <summary>Направление выстрела мимо всего (клавиша 3).</summary>
    [Export] private Vector3 _missDirection = new(-1f, 0f, 0f);

    // Общий генератор крита для всех снарядов сцены, как у оружия.
    private System.Random _critRandom = new();

    public override void _Ready()
    {
        _shooterStats.Setup(_shooterRules.ToSpec(), 0f, _shooterAgility, 0f, 0f);
        foreach (StatsComponent stats in _targetStats)
            stats.Setup(_targetRules.ToSpec(), 0f, 0f, 0f, 0f);

        _weapon.SetWielder(_shooterStats);
        _weapon.ProjectileParent = this;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Отладочные клавиши тестовой сцены, не действия ввода игры.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.Key1: FireAtTarget(); break;
            case Key.Key2: FireAtWall(); break;
            case Key.Key3: FireMiss(); break;
            case Key.Key4: FireAtShooter(); break;
            case Key.Key5: FireWithWeapon(); break;
        }
    }

    public override void _Process(double delta)
    {
        var text = new StringBuilder("1 — в мишень, 2 — в стену, 3 — мимо, 4 — «враг» в стрелка, 5 — оружием в мишень\n");
        for (int i = 0; i < _targetHealth.Count; i++)
        {
            HealthComponent health = _targetHealth[i];
            text.Append($"{(char)('A' + i)}: {health.Current:0.##}/{health.MaxHealth:0}\n");
        }
        text.Append($"Стрелок: {_shooterHealth.Current:0.##}/{_shooterHealth.MaxHealth:0}");
        _info.Text = text.ToString();
    }

    /// <summary>Выстрел снарядом сцены с уроном, характеристиками стрелка и общим генератором крита. Возвращает снаряд.</summary>
    public Projectile Fire(Vector3 position, Vector3 direction, float speed, float range, uint targetMask)
    {
        var projectile = _projectileScene.Instantiate<Projectile>();
        AddChild(projectile, forceReadableName: true);
        projectile.Launch(new ProjectileLaunch
        {
            Position = position,
            Direction = direction,
            Speed = speed,
            MaxRange = range,
            Damage = _damage,
            WeaponType = WeaponType.Ranged,
            AttackerStats = _shooterStats,
            TargetHurtboxMask = targetMask,
            CritRandom = _critRandom,
        });
        return projectile;
    }

    /// <summary>Перезапускает общий генератор крита с этим зерном.</summary>
    public void SetCritSeed(int seed)
    {
        _critRandom = new System.Random(seed);
    }

    public Projectile FireAtTarget() => FireFromMuzzle(_aimTarget.GlobalPosition, Layers.EnemyHurtbox);

    public Projectile FireAtWall() => FireFromMuzzle(_wallPoint.GlobalPosition, Layers.EnemyHurtbox);

    public Projectile FireMiss() => Fire(_muzzle.GlobalPosition, _missDirection, _speed, _range, Layers.EnemyHurtbox);

    /// <summary>Выстрел оружием стрелка в мишень A. Возвращает, начата ли атака.</summary>
    public bool FireWithWeapon()
    {
        Vector3 target = _aimTarget.GlobalPosition;
        return _weapon.TryAttackAt(target, new Vector3(target.X, 0f, target.Z));
    }

    /// <summary>Выстрел с маской HeroHurtbox: так стрелял бы враг. Летит через мишени в стрелка.</summary>
    public Projectile FireAtShooter()
    {
        Vector3 to = _muzzle.GlobalPosition - _enemyMuzzle.GlobalPosition;
        return Fire(_enemyMuzzle.GlobalPosition, to, _speed, _range, Layers.HeroHurtbox);
    }

    // Стрельба по горизонтали из точки выстрела в сторону точки, как будет стрелять лук героя.
    private Projectile FireFromMuzzle(Vector3 point, uint targetMask)
    {
        Vector3 direction = point - _muzzle.GlobalPosition;
        direction.Y = 0f;
        return Fire(_muzzle.GlobalPosition, direction, _speed, _range, targetMask);
    }
}
