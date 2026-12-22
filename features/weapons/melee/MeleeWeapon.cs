using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Оружие ближнего боя: замах, короткое окно, когда зона атаки включена, и задержка между ударами.
/// Бьёт вперёд по локальной −Z владельца, точку прицела не смотрит.
/// Тайминги берёт из MeleeWeaponDef, задержка между ударами — 1 / WeaponDef.AttackSpeed.
/// Все тайминги заданы для скорости атаки 1 и делятся на Weapon.AttackSpeed.
/// </summary>
// : Weapon — наследование, как public-наследование в C++; override ниже реализует виртуальные члены базы.
public partial class MeleeWeapon : Weapon
{
    // Допуск сравнения времени, с, как RangedWeapon.TimeEpsilon: сумма float-шагов delta не попадает в границу точно,
    // и без допуска цикл 0,6 с при скорости 0,8 длился 46 кадров вместо 45.
    private const float TimeEpsilon = 1e-4f;

    [Export] private HitboxComponent _hitbox = null!;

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

    /// <summary>Идёт замах. Задержка после замаха — «не готов», но не «занят».</summary>
    public override bool IsBusy => _swingElapsed >= 0f;

    /// <summary>Видимое действие — замах: MeleeWeaponDef.SwingDuration.</summary>
    public override float ActionDuration => _swingDuration;

    public override void _Ready()
    {
        base._Ready();
        // Зона атаки — дочерний узел и живёт столько же: отписка не нужна.
        _hitbox.HitLanded += RelayHit;
        // Генератор крита — один на оружие; зерно задаётся через SetCritSeed оружия, а не _critSeed зоны.
        _hitbox.SetCritRandom(CritRandom);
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
        }

        if (_hitboxOn && _swingElapsed + TimeEpsilon >= _windupTime + _activeTime)
        {
            _hitbox.Deactivate();
            _hitboxOn = false;
        }

        if (_swingElapsed + TimeEpsilon >= _swingDuration)
            EndSwing();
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
