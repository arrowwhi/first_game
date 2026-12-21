using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Оружие ближнего боя: замах, короткое окно, когда зона атаки включена, и задержка между ударами.
/// Ставится в начало координат владельца, бьёт вперёд по его локальной −Z. О владельце не знает:
/// владелец вызывает TryAttack и слушает SwingStarted/SwingEnded.
/// </summary>
public partial class MeleeWeapon : Node3D
{
    [Signal] public delegate void SwingStartedEventHandler();
    [Signal] public delegate void SwingEndedEventHandler();

    [Export] private HitboxComponent _hitbox = null!;

    /// <summary>От начала замаха до включения зоны атаки, с.</summary>
    [Export] private float _windupTime = 0.1f;

    /// <summary>Сколько зона атаки остаётся включённой, с.</summary>
    [Export] private float _activeTime = 0.15f;

    /// <summary>Полная длина замаха, с. По её истечении приходит SwingEnded.</summary>
    [Export] private float _swingDuration = 0.5f;

    /// <summary>Минимальный интервал между началами двух ударов, с.</summary>
    [Export] private float _cooldown = 0.6f;

    // Время от начала текущего замаха; отрицательное — замаха нет.
    private float _swingElapsed = -1f;
    private float _cooldownLeft;
    private bool _hitboxActivated;
    private bool _hitboxOn;
    private bool _enabled = true;

    public bool IsSwinging => _swingElapsed >= 0f;

    public override void _Ready()
    {
        // Замах кончается через _swingDuration и выключает зону: окно за его пределами молча урежется или не наступит.
        if (_windupTime + _activeTime > _swingDuration)
            GD.PushWarning($"{Name}: окно зоны атаки ({_windupTime} + {_activeTime} с) выходит за замах ({_swingDuration} с), удар урежется или не пройдёт.");
    }

    /// <summary>
    /// Выключенное оружие не начинает замах. Выключение прерывает текущий замах.
    /// </summary>
    // Свойство с телом геттера и сеттера: как пара методов get/set в C++, но читается и пишется как поле.
    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (!value)
                CancelSwing();
        }
    }

    /// <summary>Начинает замах. Возвращает false во время замаха, до конца задержки и у выключенного оружия.</summary>
    public bool TryAttack()
    {
        if (!_enabled || IsSwinging || _cooldownLeft > 0f)
            return false;

        _swingElapsed = 0f;
        _cooldownLeft = _cooldown;
        _hitboxActivated = false;
        EmitSignalSwingStarted();
        return true;
    }

    /// <summary>Прерывает замах: выключает зону атаки и шлёт SwingEnded. Задержка до следующего удара не сбрасывается.</summary>
    public void CancelSwing()
    {
        if (!IsSwinging)
            return;

        EndSwing();
    }

    // Таймеры ведутся здесь по delta, а не через SceneTreeTimer или Tween: так ход удара зависит
    // только от числа физических кадров и одинаков в игре и в проверке без окна.
    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        if (_cooldownLeft > 0f)
            _cooldownLeft = Mathf.Max(_cooldownLeft - dt, 0f);

        if (!IsSwinging)
            return;

        _swingElapsed += dt;

        if (!_hitboxActivated && _swingElapsed >= _windupTime)
        {
            _hitbox.Activate();
            _hitboxActivated = true;
            _hitboxOn = true;
        }

        if (_hitboxOn && _swingElapsed >= _windupTime + _activeTime)
        {
            _hitbox.Deactivate();
            _hitboxOn = false;
        }

        if (_swingElapsed >= _swingDuration)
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
        EmitSignalSwingEnded();
    }
}
