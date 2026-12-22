using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Снаряд огненного шара: обычный <see cref="Projectile"/> (полёт, стены, дальность), который сам урона не наносит,
/// а взрывается. Взрыв — удар по площади (<see cref="AreaStrike"/> без задержки) в точке пола под шаром:
/// при касании зоны получения урона врага, о стену, по достижении дальности (точка прицела) и при поглощении щитом.
/// </summary>
/// <remarks>
/// Урон снаряда 0, поэтому прямое попадание здоровья не трогает: цель получает урон один раз, от взрыва.
/// Но зона атаки с нулевым уроном не «попадает» (HitboxComponent не засчитывает удар), и базовый снаряд пролетел бы
/// цель насквозь. Поэтому касание ловится сигналом AreaEntered той же зоны атаки: Projectile и HitboxComponent
/// не меняются, наследник только добавляет подписку (как HomingProjectile добавляет наведение).
/// </remarks>
public partial class FireballProjectile : Projectile
{
    /// <summary>Шар взорвался в точке position (на полу); strike — запущенный удар по площади.</summary>
    [Signal] public delegate void ExplodedEventHandler(Vector3 position, AreaStrike strike);

    private PackedScene? _explosionScene;
    private Node? _explosionParent;
    private float _radius;
    private float _damage;
    private StatsComponent? _attackerStats;
    private float _floorY;
    private bool _exploded;

    /// <summary>Шар уже взорвался.</summary>
    public bool HasExploded => _exploded;

    public override void _Ready()
    {
        base._Ready();
        // Зона и сигналы базового класса — свои дочерние узлы и свой объект: отписка не нужна.
        Hitbox.AreaEntered += OnHitboxAreaEntered;
        Expired += OnExpired;
        Absorbed += OnAbsorbed;
    }

    /// <summary>
    /// Числа взрыва. Звать до Launch. parent — куда положить удар по площади (обычно туда же, где лежит шар),
    /// floorY — высота пола, на которой встаёт круг взрыва.
    /// </summary>
    public void SetupExplosion(PackedScene explosionScene, Node parent, float radius, float damage, StatsComponent? attackerStats, float floorY)
    {
        _explosionScene = explosionScene;
        _explosionParent = parent;
        _radius = radius;
        _damage = damage;
        _attackerStats = attackerStats;
        _floorY = floorY;
    }

    // Касание зоны цели. Сигнал физики: удар по площади создаётся здесь же, его зона включается отложенно
    // (HitboxComponent ставит Monitoring через SetDeferred), так что из обработчика физики это можно.
    private void OnHitboxAreaEntered(Area3D area)
    {
        if (_exploded || IsFinished || area is not HurtboxComponent)
            return;

        Explode();
        // Шар своё отлетал: дальше не летит и больше ничего не задевает. Finish базового класса закрыт,
        // поэтому то же самое руками: выключить зону и полёт, удалить в конце кадра.
        Hitbox.Deactivate();
        SetPhysicsProcess(false);
        QueueFree();
    }

    // Стена, дальность или время жизни: Expired приходит до QueueFree, GlobalPosition — точка, где шар погас.
    private void OnExpired() => Explode();

    private void OnAbsorbed(HurtboxComponent target, float absorbed) => Explode();

    private void Explode()
    {
        if (_exploded)
            return;
        _exploded = true;

        if (_explosionScene == null || _explosionParent == null || !IsInstanceValid(_explosionParent))
        {
            GD.PushError($"{Name}: не заданы числа взрыва (SetupExplosion), шар погас без взрыва.");
            return;
        }

        var position = new Vector3(GlobalPosition.X, _floorY, GlobalPosition.Z);
        var strike = _explosionScene.Instantiate<AreaStrike>();
        _explosionParent.AddChild(strike);
        strike.Launch(new AreaStrikeLaunch
        {
            Position = position,
            Radius = _radius,
            Delay = 0f,
            Damage = _damage,
            WeaponType = Game.Core.Combat.WeaponType.Magic,
            TargetHurtboxMask = TargetHurtboxMask,
            AttackerStats = _attackerStats,
        });
        EmitSignalExploded(position, strike);
    }
}
