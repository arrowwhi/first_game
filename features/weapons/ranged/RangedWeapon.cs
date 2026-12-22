using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Дальнобойное оружие: цикл выстрела «натяжение → вылет снаряда → остаток цикла».
/// Снаряд летит по горизонтали в сторону точки прицела из точки вылета (дочерний узел Muzzle).
/// Числа берёт из RangedWeaponDef: цикл 1 / WeaponDef.AttackSpeed, натяжение DrawTime, скорость снаряда ProjectileSpeed,
/// дальность WeaponDef.Range. Все времена — при скорости атаки 1, делятся на Weapon.AttackSpeed.
/// Урон считает зона атаки снаряда формулой с типом Ranged (мощь от Ловкости): оружие только передаёт числа через SpawnProjectile.
/// </summary>
public partial class RangedWeapon : Weapon
{
    // Допуск сравнения времени, с. Время копится сложением float-шагов delta, а 1/60 в float неточно:
    // при скорости 0,8 сумма 50 шагов по 0,8/60 выходит чуть меньше цикла 1/1,5 с, и цикл длился бы 51 кадр вместо 50.
    // 0,1 мс много больше ошибки округления и много меньше кадра (16,7 мс), поэтому на темп не влияет.
    private const float TimeEpsilon = 1e-4f;

    /// <summary>Точка вылета снаряда. Её высота — высота полёта: снаряд летит горизонтально.</summary>
    [Export] private Node3D _muzzle = null!;

    // Числа из RangedWeaponDef. Пишет Setup.
    private PackedScene? _projectileScene;
    private float _projectileSpeed;
    private float _drawTime;
    private float _cycle;

    // Время от начала текущего цикла в «секундах при скорости 1»; отрицательное — цикла нет, можно стрелять.
    // Цикл идёт и после Cancel: прерванный выстрел не ускоряет следующий.
    private float _cycleElapsed = -1f;
    private bool _shooting;
    private bool _released;

    // Направление выстрела, взятое в кадре TryAttack: владелец во время выстрела не поворачивается.
    private Vector3 _direction;

    /// <summary>Идёт выстрел: от TryAttack до конца цикла, если его не прервали.</summary>
    public override bool IsBusy => _shooting;

    public override void Setup(WeaponDef def)
    {
        base.Setup(def);

        // Проверка типа с объявлением переменной: как dynamic_cast с проверкой на nullptr в C++.
        if (def is not RangedWeaponDef ranged)
        {
            GD.PushError($"{Name}: дальнобойному оружию нужен RangedWeaponDef, а задан {def.GetType().Name} ({def.Id}).");
            return;
        }

        _projectileScene = ranged.ProjectileScene;
        _projectileSpeed = ranged.ProjectileSpeed;
        _drawTime = ranged.DrawTime;
        _cycle = ranged.AttackSpeed > 0f ? 1f / ranged.AttackSpeed : 0f;

        if (_projectileScene == null)
            GD.PushError($"{Name}: в {ranged.Id} не задан ProjectileScene, оружие не стреляет.");

        // Цикл кончается раньше натяжения — снаряд не вылетит никогда.
        if (_drawTime > _cycle)
            GD.PushWarning($"{Name}: натяжение ({_drawTime} с) длиннее цикла выстрела ({_cycle} с) в {ranged.Id}, снаряд не вылетит.");
    }

    /// <summary>
    /// Начинает выстрел в сторону точки прицела по горизонтали. Возвращает false у выключенного оружия,
    /// во время выстрела и до конца цикла прерванного выстрела.
    /// </summary>
    public override bool TryAttack(Vector3 aimPoint)
    {
        if (!Enabled || _cycleElapsed >= 0f || _projectileScene == null)
            return false;

        _direction = AimDirection(aimPoint);
        _cycleElapsed = 0f;
        _shooting = true;
        _released = false;
        EmitSignalAttackStarted();
        return true;
    }

    /// <summary>
    /// Прерывает выстрел: снаряд, ещё не вылетевший, уже не вылетит; приходит AttackEnded.
    /// Без выстрела ничего не делает. Цикл (задержку до следующего выстрела) не сбрасывает.
    /// </summary>
    public override void Cancel()
    {
        if (!IsBusy)
            return;

        EndShot();
    }

    // Таймеры ведутся здесь по delta, как у MeleeWeapon: ход выстрела зависит только от числа физических кадров
    // и одинаков в игре и в проверке без окна. delta умножается на скорость атаки, а не времена делятся на неё:
    // смена скорости посреди цикла не даёт скачка.
    public override void _PhysicsProcess(double delta)
    {
        if (_cycleElapsed < 0f)
            return;

        _cycleElapsed += (float)delta * AttackSpeed;

        if (_shooting && !_released && _cycleElapsed + TimeEpsilon >= _drawTime)
        {
            _released = true;
            Release();
        }

        if (_cycleElapsed + TimeEpsilon >= _cycle)
        {
            _cycleElapsed = -1f;
            if (_shooting)
                EndShot();
        }
    }

    // Направление от вертикальной оси владельца (начало координат оружия) к точке прицела, по горизонтали.
    // Не от точки вылета: она смещена вбок и вперёд, и к близкой точке прицела стрела ушла бы под большим углом.
    // Так стрела летит параллельно взгляду владельца, который смотрит на точку прицела.
    private Vector3 AimDirection(Vector3 aimPoint)
    {
        Vector3 direction = aimPoint - GlobalPosition;
        direction.Y = 0f;
        if (!direction.IsZeroApprox())
            return direction.Normalized();

        Vector3 forward = -GlobalBasis.Z;
        forward.Y = 0f;
        return forward.IsZeroApprox() ? Vector3.Forward : forward.Normalized();
    }

    private void Release()
    {
        if (_projectileScene == null)
            return;

        SpawnProjectile(_projectileScene, LaunchPosition(), _direction, _projectileSpeed);
    }

    // Точка вылета вынесена вперёд владельца: у стены тоньше этого выноса она оказалась бы по ту сторону,
    // и снаряд вылетел бы из-за стены. Поэтому луч от оси владельца на той же высоте до точки вылета:
    // если по пути стена, снаряд стартует на её грани и гаснет о неё сразу.
    private Vector3 LaunchPosition()
    {
        Vector3 muzzle = _muzzle.GlobalPosition;
        Vector3 axis = new(GlobalPosition.X, muzzle.Y, GlobalPosition.Z);
        if (axis.IsEqualApprox(muzzle))
            return muzzle;

        var query = PhysicsRayQueryParameters3D.Create(axis, muzzle, Layers.World);
        query.CollideWithBodies = true;
        query.CollideWithAreas = false;
        Godot.Collections.Dictionary hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 ? muzzle : hit["position"].AsVector3();
    }

    private void EndShot()
    {
        _shooting = false;
        EmitSignalAttackEnded();
    }
}
