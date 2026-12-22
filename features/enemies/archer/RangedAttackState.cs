using Game.Core.Combat;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Enemies;

/// <summary>
/// Выстрел стрелка: замах-прицеливание (стрелок стоит и доворачивается к цели), в начале активной фазы —
/// стрела из дула арбалета в ту точку, где цель была в этот момент, по прямой и по горизонтали, затем короткое
/// восстановление. Дальше — <see cref="ArcherDef.ShotPause"/>, за которую стрелок снова держит дистанцию.
/// Начать выстрел можно, только если между стрелком и целью нет стены (<see cref="HasLineOfFire"/>).
/// </summary>
/// <remarks>
/// Стрела — общий <see cref="Projectile"/>, после вылета она живёт сама и стрелка не знает: смерть стрелка
/// её не трогает. Щит героя гасит её сам (Projectile.Absorbed), стрелку делать для этого ничего не нужно.
/// Прерванный замах (попадание, смерть, пропажа цели) стрелу не выпускает: она создаётся только в OnActiveStarted.
/// </remarks>
[GlobalClass]
public partial class RangedAttackState : EnemyAttackState
{
    // Допуск сравнения времени, с, как RangedWeapon.TimeEpsilon: время копится шагами delta, а 1/60 в float
    // неточно, и пауза без допуска иногда длилась бы на кадр дольше.
    private const float TimeEpsilon = 1e-4f;

    /// <summary>
    /// Дуло арбалета: откуда по горизонтали вылетает стрела. Узел на кости руки и двигается вместе с клипом,
    /// поэтому берётся только его положение в плоскости пола, а высота полёта — постоянная <see cref="_aimHeight"/>.
    /// </summary>
    [Export] private Node3D _muzzle = null!;

    /// <summary>
    /// Высота линии огня и полёта стрелы над ногами стрелка, м: примерно высота дула в позе прицеливания.
    /// Дуло на кости руки в беге и стойке опускается почти до пола (а то и ниже), а короткий замах (высокая
    /// скорость атаки, другой клип) может не успеть поднять руку. Поэтому и проверка линии огня, и полёт стрелы
    /// идут на этой постоянной высоте: что проверено, туда стрела и летит.
    /// </summary>
    [Export] private float _aimHeight = 1.2f;

    /// <summary>Клип выстрела: ставится в начале активной фазы. Клип замаха — Enemy.AttackAnimation.</summary>
    [Export] private StringName _shootAnimation = "2H_Ranged_Shoot";

    private ArcherDef? _def;
    // Время врага (Enemy.Clock), с которого снова можно начать замах. Пауза переживает смену состояния.
    private float _pauseUntil = float.NegativeInfinity;

    protected override void OnSetup()
    {
        // `as` — приведение без исключения, как dynamic_cast у указателя в C++: не тот тип — null.
        _def = Enemy.Def as ArcherDef;
        if (_def == null)
            GD.PushError($"{Enemy.Name}: выстрелу ({Name}) нужен ArcherDef, а задан {Enemy.Def?.GetType().Name ?? "null"}. Стрелок не стреляет.");
        else if (_def.ProjectileScene == null)
            GD.PushError($"{Enemy.Name}: в {_def.Id} не задан ProjectileScene. Стрелок не стреляет.");
    }

    /// <summary>
    /// Выстрел можно начать: отсчёт атаки и пауза после прошлой стрелы прошли, цель не дальше AttackRange
    /// и между стрелком и целью нет стены.
    /// </summary>
    public override bool CanStart(float distanceToTarget)
    {
        if (_def?.ProjectileScene == null || !base.CanStart(distanceToTarget))
            return false;
        if (Enemy.Clock + TimeEpsilon < _pauseUntil)
            return false;
        return HasLineOfFire();
    }

    /// <summary>
    /// Между стрелком и живой целью нет стены: луч по слою world от вертикальной оси стрелка до цели
    /// на высоте <see cref="_aimHeight"/>. Без живой цели — false.
    /// </summary>
    public bool HasLineOfFire()
    {
        if (!Enemy.HasLiveTarget)
            return false;

        float height = AimHeightY;
        Vector3 from = new(Enemy.GlobalPosition.X, height, Enemy.GlobalPosition.Z);
        Vector3 target = Enemy.Target!.GlobalPosition;
        Vector3 to = new(target.X, height, target.Z);
        return CastWorld(from, to) is null;
    }

    protected override void OnActiveStarted()
    {
        // Пауза идёт от вылета стрелы, даже если стрелы не будет: замах всё равно потрачен.
        _pauseUntil = Enemy.Clock + _def!.ShotPause / Enemy.AttackSpeed;

        Enemy.PlayAnimation(_shootAnimation, restart: true, speed: Enemy.AttackSpeed);

        // Машина уводит в покой при смерти или пропаже цели раньше этого кадра; проверка — страховка.
        if (!Enemy.HasLiveTarget || _def.ProjectileScene == null)
            return;

        Fire(Enemy.Target!.GlobalPosition);
    }

    // Стрела в точку aimPoint по горизонтали: направление фиксируется здесь, в конце замаха.
    private void Fire(Vector3 aimPoint)
    {
        Vector3 from = LaunchPosition();

        // Линия огня проверяется от оси стрелка, а дуло смещено вбок: у самого края колонны ось видит цель,
        // а дуло нет. Тогда стрела вылетает с оси — сдвиг меньше полуметра глазом не заметен,
        // а в край колонны стрелок не стреляет. Если цель закрыта и от оси (успела спрятаться за время
        // замаха), стрела летит из дула и гаснет о укрытие: так укрытие и работает.
        Vector3 axis = new(Enemy.GlobalPosition.X, from.Y, Enemy.GlobalPosition.Z);
        Vector3 aimAtHeight = new(aimPoint.X, from.Y, aimPoint.Z);
        if (CastWorld(from, aimAtHeight) is not null && CastWorld(axis, aimAtHeight) is null)
            from = axis;

        // Направление — от дула к точке: стрела проходит ровно там, где цель была в момент выстрела.
        // Если цель ближе дула (стоит вплотную, между осью и дулом), такое направление смотрело бы назад —
        // тогда берётся направление от оси стрелка.
        Vector3 direction = Flat(aimPoint - from);
        Vector3 fromAxis = Flat(aimPoint - Enemy.GlobalPosition);
        if (direction.IsZeroApprox() || direction.Dot(fromAxis) <= 0f)
            direction = fromAxis.IsZeroApprox() ? Flat(-Enemy.GlobalBasis.Z) : fromAxis;
        if (direction.IsZeroApprox())
            return;

        // Instantiate() отдаёт Node; `as` — проверка типа корня без исключения, как dynamic_cast в C++.
        Node node = _def!.ProjectileScene!.Instantiate();
        if (node is not Projectile projectile)
        {
            GD.PushError($"{Enemy.Name}: корень ProjectileScene в {_def.Id} не Projectile, стрела не выпущена.");
            node.Free();
            return;
        }

        // Сначала в дерево, потом Launch: снаряд проверяет, что он в дереве. Родитель — мир, а не стрелок:
        // стрела не двигается вместе с ним и долетает после его смерти.
        Enemy.AddToWorld(projectile);
        projectile.Launch(new ProjectileLaunch
        {
            Position = from,
            Direction = direction,
            Speed = _def.ProjectileSpeed,
            MaxRange = _def.ProjectileRange,
            Damage = _def.AttackDamage,
            WeaponType = WeaponType.Ranged,
            TargetHurtboxMask = Layers.HeroHurtbox,
            AttackerStats = Enemy.Stats,
        });
    }

    // Высота линии огня и полёта стрелы в мире.
    private float AimHeightY => Enemy.GlobalPosition.Y + _aimHeight;

    // Точка вылета: дуло по горизонтали, на высоте линии огня. Дуло вынесено вперёд и вбок от стрелка:
    // у стены оно может оказаться по ту сторону. Поэтому луч от оси стрелка до дула на той же высоте:
    // если по пути стена, стрела стартует на её грани и гаснет о неё сразу (как RangedWeapon.LaunchPosition).
    private Vector3 LaunchPosition()
    {
        float height = AimHeightY;
        Vector3 muzzle = new(_muzzle.GlobalPosition.X, height, _muzzle.GlobalPosition.Z);
        Vector3 axis = new(Enemy.GlobalPosition.X, height, Enemy.GlobalPosition.Z);
        if (axis.IsEqualApprox(muzzle))
            return muzzle;
        return CastWorld(axis, muzzle) ?? muzzle;
    }

    // Первая точка стены (тело на слое world) на отрезке или null, если стены нет.
    // Vector3? — значение, которого может не быть, как std::optional<Vector3> в C++.
    private Vector3? CastWorld(Vector3 from, Vector3 to)
    {
        if (from.IsEqualApprox(to))
            return null;

        // Луч пускается каждый кадр, пока стрелок ищет линию огня. Обёртки C# над объектами движка (запрос,
        // мир, словарь ответа) иначе ждали бы сборщика мусора, а неубранная обёртка мира к выходу из игры
        // держит мир и его физическое пространство: движок пишет об утечке. `using` освобождает их в конце
        // метода, как деструктор локального объекта в C++ (RAII).
        using var query = PhysicsRayQueryParameters3D.Create(from, to, Layers.World);
        query.CollideWithBodies = true;
        query.CollideWithAreas = false;
        using World3D world = Enemy.GetWorld3D();
        using Godot.Collections.Dictionary hit = world.DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 ? null : hit["position"].AsVector3();
    }

    private static Vector3 Flat(Vector3 v) => new(v.X, 0f, v.Z);
}
