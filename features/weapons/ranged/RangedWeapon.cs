using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Дальнобойное оружие: цикл выстрела «натяжение → вылет снаряда → остаток цикла».
/// Занято (IsBusy) только натяжение: после вылета стрелы владелец бежит и поворачивается свободно,
/// а следующий выстрел ждёт конца цикла (TryAttack вернёт false).
/// Снаряд летит по горизонтали в сторону WeaponAim.AimPoint из точки вылета (дочерний узел Muzzle).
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
    // Цикл идёт и после Cancel и у выключенного оружия: прерванный выстрел и смена оружия не ускоряют следующий.
    private float _cycleElapsed = -1f;

    // Идёт натяжение: от TryAttack до вылета стрелы, если его не прервали.
    private bool _drawing;

    // Направление выстрела, взятое в кадре TryAttack: владелец во время выстрела не поворачивается.
    private Vector3 _direction;

    /// <summary>Идёт натяжение: от TryAttack до вылета стрелы, если его не прервали. Остаток цикла — «не готов», но не «занят».</summary>
    public override bool IsBusy => _drawing;

    /// <summary>Видимое действие — весь цикл выстрела (натяжение, выстрел, возврат): 1 / WeaponDef.AttackSpeed.</summary>
    public override float ActionDuration => _cycle;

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
    /// Начинает выстрел в сторону aim.AimPoint по горизонтали. Возвращает false у выключенного оружия
    /// и до конца цикла предыдущего выстрела (в том числе прерванного).
    /// </summary>
    public override bool TryAttack(in WeaponAim aim)
    {
        if (!Enabled || _cycleElapsed >= 0f || _projectileScene == null)
            return false;

        _direction = AimDirection(aim.AimPoint);
        _cycleElapsed = 0f;
        _drawing = true;
        EmitSignalAttackStarted();
        return true;
    }

    /// <summary>
    /// Прерывает натяжение: снаряд, ещё не вылетевший, уже не вылетит; приходит AttackEnded.
    /// Без натяжения (в том числе после вылета стрелы) ничего не делает. Цикл (задержку до следующего выстрела) не сбрасывает.
    /// </summary>
    public override void Cancel()
    {
        if (!IsBusy)
            return;

        EndDraw();
    }

    // Таймеры ведутся здесь по delta, как у MeleeWeapon: ход выстрела зависит только от числа физических кадров
    // и одинаков в игре и в проверке без окна. delta умножается на скорость атаки, а не времена делятся на неё:
    // смена скорости посреди цикла не даёт скачка.
    public override void _PhysicsProcess(double delta)
    {
        if (_cycleElapsed < 0f)
            return;

        _cycleElapsed += (float)delta * AttackSpeed;

        // Вылет стрелы кончает натяжение: AttackEnded приходит здесь, а не в конце цикла.
        if (_drawing && _cycleElapsed + TimeEpsilon >= _drawTime)
        {
            Release();
            EndDraw();
        }

        if (_cycleElapsed + TimeEpsilon >= _cycle)
        {
            _cycleElapsed = -1f;
            // Натяжение длиннее цикла (ошибка данных, о ней предупреждает Setup): стрела уже не вылетит.
            if (_drawing)
                EndDraw();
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

    /// <summary>
    /// Выпускает дополнительную стрелу: та же сцена, скорость, дальность, урон × damageFactor, тип и крит, что у обычного
    /// выстрела, но из точки position в направлении direction (берётся горизонтальная часть). Цикл выстрела не трогает
    /// и ProjectileFired не шлёт: вторая стрела раздвоения сама не раздваивается. Попадания приходят в HitLanded.
    /// Возвращает снаряд; null — у оружия нет сцены снаряда или направление нулевое.
    /// </summary>
    public Projectile? FireExtraProjectile(Vector3 position, Vector3 direction, float damageFactor)
    {
        direction.Y = 0f;
        if (_projectileScene == null || direction.IsZeroApprox())
            return null;

        return SpawnExtraProjectile(_projectileScene, position, direction.Normalized(), _projectileSpeed, damageFactor);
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

    private void EndDraw()
    {
        _drawing = false;
        EmitSignalAttackEnded();
    }
}
