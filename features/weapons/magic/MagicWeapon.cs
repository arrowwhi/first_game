using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Магическое оружие (посох). Атака — короткий каст (CastTime), в конце которого оружие либо выпускает
/// наводящийся снаряд в сторону WeaponAim.AimPoint, либо ставит удар по площади в WeaponAim.FloorPoint
/// (точку пола под курсором; без прицела — под ноги владельца). Точку пола считает владелец, камеру оружие не знает.
/// Форма и числа — из MagicWeaponDef; задержка между атаками — 1 / WeaponDef.AttackSpeed.
/// Каст и задержка заданы для скорости атаки 1 и делятся на Weapon.AttackSpeed; задержку удара по площади
/// владелец не ускоряет. Маны обычная атака не тратит.
/// Снаряды и удары живут в GetProjectileParent() и переживают оружие.
/// </summary>
public partial class MagicWeapon : Weapon
{
    /// <summary>
    /// Поставлен удар по площади обычной атакой (форма Area): удар сразу после Launch, до срабатывания.
    /// Нужен способностям, которые отвечают на удар целиком (цепная молния — одна цепь на удар, шаг 8).
    /// </summary>
    [Signal] public delegate void StrikePlacedEventHandler(AreaStrike strike);

    // Меньше этого (с) задержка считается кончившейся. const — константа времени компиляции, как constexpr в C++.
    private const float CooldownEpsilon = 1e-4f;

    /// <summary>Высота выпуска снаряда над началом координат оружия (ногами владельца), м.</summary>
    [Export] private float _muzzleHeight = 1.2f;

    private MagicWeaponDef? _magic;
    private float _castTime;
    private float _cooldown;

    // Время от начала текущего каста; отрицательное — каста нет.
    private float _castElapsed = -1f;
    private float _cooldownLeft;
    private Vector3 _aimPoint;

    // Точка пола для удара по площади: берётся из прицела в момент нажатия (за время каста владелец может сдвинуться).
    private Vector3 _floorPoint;

    private float _areaRadiusScale = 1f;

    /// <summary>Идёт каст. Задержка после каста — «не готов», но не «занят».</summary>
    public override bool IsBusy => _castElapsed >= 0f;

    /// <summary>Видимое действие — каст: MagicWeaponDef.CastTime.</summary>
    public override float ActionDuration => _castTime;

    /// <summary>Форма атаки текущего описания; без MagicWeaponDef — Homing.</summary>
    public MagicForm Form => _magic?.Form ?? MagicForm.Homing;

    /// <summary>Сколько секунд (при скорости 1) осталось до следующей атаки. Для проверок и подсказки.</summary>
    public float CooldownLeft => _cooldownLeft;

    /// <summary>
    /// Множитель радиуса удара по площади: итог — MagicWeaponDef.AreaRadius × AreaRadiusScale. 1 — без изменений;
    /// не положительное считается за 1. Ставит способность (увеличенная площадь, шаг 8); ресурс не меняется.
    /// </summary>
    public float AreaRadiusScale
    {
        get => _areaRadiusScale;
        set => _areaRadiusScale = value > 0f ? value : 1f;
    }

    /// <summary>Радиус удара по площади с множителем, м; без MagicWeaponDef — 0.</summary>
    public float AreaRadius => (_magic?.AreaRadius ?? 0f) * _areaRadiusScale;

    /// <summary>
    /// Применяет числа посоха. Можно звать повторно с другим описанием (смена формы): идущий каст прерывается,
    /// задержка до следующей атаки сохраняется.
    /// </summary>
    public override void Setup(WeaponDef def)
    {
        Cancel();
        base.Setup(def);

        if (def is not MagicWeaponDef magic)
        {
            GD.PushError($"{Name}: магическому оружию нужен MagicWeaponDef, а задан {def.GetType().Name} ({def.Id}).");
            _magic = null;
            return;
        }

        _magic = magic;
        _castTime = Mathf.Max(magic.CastTime, 0f);
        _cooldown = magic.AttackSpeed > 0f ? 1f / magic.AttackSpeed : 0f;

        if (_castTime > _cooldown)
            GD.PushWarning($"{Name}: каст ({_castTime} с) длиннее задержки между атаками ({_cooldown} с) в {magic.Id}: темп атак задаст каст.");

        PackedScene? scene = magic.Form == MagicForm.Homing ? magic.ProjectileScene : magic.AreaScene;
        if (scene == null)
            GD.PushError($"{Name}: в {magic.Id} не задана сцена для формы {magic.Form}, атака ничего не выпустит.");
    }

    /// <summary>
    /// Начинает каст по прицелу. Снаряд или удар появятся в конце каста (CastTime); точки прицела запоминаются сейчас.
    /// Возвращает false во время каста, до конца задержки и у выключенного оружия.
    /// </summary>
    public override bool TryAttack(in WeaponAim aim)
    {
        if (!Enabled || IsBusy || _cooldownLeft > 0f || _magic == null)
            return false;

        _aimPoint = aim.AimPoint;
        _floorPoint = aim.FloorPoint;
        _castElapsed = 0f;
        _cooldownLeft = _cooldown;
        EmitSignalAttackStarted();

        // Мгновенный каст: выпуск сразу, без ожидания физического кадра.
        if (_castTime <= 0f)
            FinishCast();
        return true;
    }

    /// <summary>Прерывает каст без выпуска и шлёт AttackEnded. Уже выпущенное летит дальше. Задержка не сбрасывается.</summary>
    public override void Cancel()
    {
        if (!IsBusy)
            return;

        _castElapsed = -1f;
        EmitSignalAttackEnded();
    }

    // Таймеры по delta в «секундах при скорости 1», как у MeleeWeapon.
    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta * AttackSpeed;

        if (_cooldownLeft > 0f)
        {
            _cooldownLeft -= dt;
            // Сумма float-шагов 1/60 не попадает в ноль точно: остаток в миллионные доли секунды сдвинул бы
            // следующую атаку на целый кадр (51 кадр вместо 50 при 1,2 атаки/с). Такой остаток считаем нулём.
            if (_cooldownLeft < CooldownEpsilon)
                _cooldownLeft = 0f;
        }

        if (!IsBusy)
            return;

        _castElapsed += dt;
        if (_castElapsed >= _castTime)
            FinishCast();
    }

    private void FinishCast()
    {
        _castElapsed = -1f;
        if (_magic != null)
        {
            if (_magic.Form == MagicForm.Homing)
                ReleaseProjectile(_magic);
            else
                PlaceStrike(_magic);
        }
        EmitSignalAttackEnded();
    }

    // Снаряд вылетает с высоты _muzzleHeight по горизонтали в сторону точки прицела.
    private void ReleaseProjectile(MagicWeaponDef magic)
    {
        if (magic.ProjectileScene == null)
            return;

        Vector3 start = GlobalPosition + Vector3.Up * _muzzleHeight;
        Vector3 direction = _aimPoint - start;
        direction.Y = 0f;
        if (direction.IsZeroApprox())
            direction = -GlobalBasis.Z;

        Projectile projectile = SpawnProjectile(magic.ProjectileScene, start, direction, magic.ProjectileSpeed);
        // as — приведение без исключения: null, если тип не тот (как dynamic_cast указателя в C++).
        // Сцена с обычным снарядом тоже годится: он просто полетит прямо.
        (projectile as HomingProjectile)?.SetHoming(magic.TurnSpeed, magic.SeekRadius, magic.SeekAngle);
    }

    /// <summary>
    /// Точка удара по площади для точки пола: не дальше Range от оружия по горизонтали, в ту же сторону,
    /// на высоте точки пола. Открыт для проверок.
    /// </summary>
    public Vector3 ClampStrikePoint(Vector3 floorPoint) => ClampToRange(floorPoint);

    // Точка на полу не дальше Range от оружия по горизонтали, в ту же сторону.
    private Vector3 ClampToRange(Vector3 floorPoint)
    {
        Vector3 offset = floorPoint - GlobalPosition;
        offset.Y = 0f;
        if (offset.Length() > Range)
            offset = offset.Normalized() * Range;
        Vector3 point = GlobalPosition + offset;
        point.Y = floorPoint.Y;
        return point;
    }

    private void PlaceStrike(MagicWeaponDef magic)
    {
        if (magic.AreaScene == null)
            return;

        var strike = magic.AreaScene.Instantiate<AreaStrike>();
        GetProjectileParent().AddChild(strike);
        // Удар может пережить оружие: связь движковая, как у снаряда (см. Weapon.SpawnProjectile).
        strike.Connect(AreaStrike.SignalName.Hit, Callable.From<HurtboxComponent, float, bool>(RelayHit));
        strike.Launch(new AreaStrikeLaunch
        {
            Position = ClampToRange(_floorPoint),
            Radius = magic.AreaRadius * _areaRadiusScale,
            Delay = magic.AreaDelay,
            Damage = Damage,
            WeaponType = magic.Type,
            TargetHurtboxMask = TargetHurtboxMask,
            AttackerStats = Wielder,
            CritRandom = CritRandom,
        });
        EmitSignalStrikePlaced(strike);
    }
}
