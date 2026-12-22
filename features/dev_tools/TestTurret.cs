using Game.Core.Combat;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая турель: неподвижно стоит и стреляет базовым снарядом (Projectile) по горизонтали в цель.
/// Нужна, чтобы проверять щит до появления скелета-стрелка (шаг 7). Оружия у неё нет: снаряд запускается
/// прямо через Projectile.Launch с маской Layers.HeroHurtbox. Свои характеристики — по правилам врагов.
/// В игру не входит.
/// </summary>
public partial class TestTurret : Node3D
{
    [Export] private PackedScene _projectileScene = null!;

    /// <summary>В кого стрелять. Без цели турель стреляет вперёд (локальная −Z).</summary>
    [Export] private Node3D? _target;

    /// <summary>Куда класть снаряды. Если не задан — текущая сцена дерева.</summary>
    [Export] private Node? _projectileParent;

    [Export] private StatsComponent _stats = null!;

    /// <summary>Правила характеристик турели: обычно правила врагов. Основные все 0.</summary>
    [Export] private StatRulesDef? _statRules;

    [Export] private CombatRulesDef? _combatRules;

    /// <summary>Урон снаряда до брони цели.</summary>
    [Export] private float _damage = 10f;

    /// <summary>Скорость снаряда, м/с.</summary>
    [Export] private float _projectileSpeed = 12f;

    /// <summary>Наибольший путь снаряда, м.</summary>
    [Export] private float _range = 30f;

    /// <summary>Высота вылета над основанием турели, м.</summary>
    [Export] private float _muzzleHeight = 1.2f;

    /// <summary>Стрелять самой каждые _fireInterval секунд.</summary>
    [Export] private bool _autoFire;

    [Export] private float _fireInterval = 1.5f;

    private float _cooldown;

    /// <summary>Стреляет ли турель сама. Включается из отладочной сцены.</summary>
    public bool AutoFire
    {
        get => _autoFire;
        set
        {
            _autoFire = value;
            _cooldown = 0f;
        }
    }

    public override void _Ready()
    {
        if (_statRules != null)
            _stats.Setup(_statRules.ToSpec(), 0f, 0f, 0f, 0f);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_autoFire)
            return;

        _cooldown -= (float)delta;
        if (_cooldown > 0f)
            return;

        _cooldown = _fireInterval;
        Fire();
    }

    /// <summary>Выпускает один снаряд в цель (по горизонтали). Возвращает снаряд.</summary>
    public Projectile Fire()
    {
        Vector3 start = GlobalPosition + Vector3.Up * _muzzleHeight;
        Vector3 direction = _target != null && IsInstanceValid(_target)
            ? _target.GlobalPosition + Vector3.Up * _muzzleHeight - start
            : -GlobalBasis.Z;
        direction.Y = 0f;
        if (direction.IsZeroApprox())
            direction = -GlobalBasis.Z;
        // Ствол смотрит туда, куда летит снаряд: перед турели — локальная −Z, отсюда угол atan2(−x, −z).
        Rotation = new Vector3(0f, Mathf.Atan2(-direction.X, -direction.Z), 0f);

        var projectile = _projectileScene.Instantiate<Projectile>();
        // ?? — «если слева null, взять правое», цепочкой: как a ? a : (b ? b : c) в C++.
        (_projectileParent ?? GetTree().CurrentScene ?? GetTree().Root).AddChild(projectile);
        projectile.Launch(new ProjectileLaunch
        {
            Position = start,
            Direction = direction,
            Speed = _projectileSpeed,
            MaxRange = _range,
            Damage = _damage,
            WeaponType = WeaponType.Ranged,
            TargetHurtboxMask = Layers.HeroHurtbox,
            AttackerStats = _stats,
            CombatRules = _combatRules,
        });
        return projectile;
    }
}
