using Game.Core.Combat;
using Game.Hud;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена отклика на попадание (шаг 12): герой, мишень перед ним, следящая камера и HUD.
/// Кнопки бьют мишень обычным и критическим ударом, бьют героя в поднятый щит и в спину, лечат героя, ставят
/// удар по площади на мишень и трясут камеру; галочки выключают цифры, вспышки и тряску. Удары идут прямо
/// в зоны получения урона (TakeHitDetailed), мимо формулы: числа видны такими, какими заданы. В игру не входит.
/// </summary>
public partial class HitFeedbackTest : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private HudRoot _hud = null!;
    [Export] private FollowCamera _camera = null!;

    /// <summary>Мишень: узел с дочерними HealthComponent и HurtboxComponent (слой EnemyHurtbox).</summary>
    [Export] private Node3D _target = null!;
    [Export] private HurtboxComponent _targetHurtbox = null!;
    [Export] private HurtboxComponent _heroHurtbox = null!;

    /// <summary>Сцена удара по площади (посох): ставится на мишень кнопкой «Удар по площади».</summary>
    [Export] private PackedScene _areaStrikeScene = null!;

    [Export] private float _hitDamage = 12f;
    [Export] private float _critDamage = 31f;
    [Export] private float _blockDamage = 10f;
    [Export] private float _heroDamage = 8f;
    [Export] private float _heal = 15f;
    [Export] private float _areaDamage = 20f;
    [Export] private float _areaRadius = 2f;
    [Export] private float _areaDelay = 0.4f;

    /// <summary>Сила тряски кнопки «Тряска»: как при смерти босса.</summary>
    [Export] private float _strongShake = 0.8f;

    /// <summary>Откуда приходит удар по герою, м от него: спереди (в щит) или сзади.</summary>
    [Export] private float _sourceDistance = 3f;

    [Export] private Button _hitButton = null!;
    [Export] private Button _critButton = null!;
    [Export] private Button _blockButton = null!;
    [Export] private Button _heroHitButton = null!;
    [Export] private Button _healButton = null!;
    [Export] private Button _areaButton = null!;
    [Export] private Button _shakeButton = null!;
    [Export] private CheckButton _numbersToggle = null!;
    [Export] private CheckButton _effectsToggle = null!;
    [Export] private CheckButton _shakeToggle = null!;

    public override void _Ready()
    {
        // Дети уже прошли _Ready: герой, мишень, камера и HUD готовы.
        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        // Через слоты оружия HUD передаёт героя и отклику на попадание.
        _hud.SetupWeapons(_hero);
        _hud.HitFeedback.TrackTarget(_target);

        // Кнопки — дочерние узлы сцены и живут столько же: отписка не нужна.
        _hitButton.Pressed += Hit;
        _critButton.Pressed += Crit;
        _blockButton.Pressed += Block;
        _heroHitButton.Pressed += HitHero;
        _healButton.Pressed += HealHero;
        _areaButton.Pressed += PlaceAreaStrike;
        _shakeButton.Pressed += StrongShake;

        _numbersToggle.ButtonPressed = _hud.HitFeedback.DamageNumbersEnabled;
        _effectsToggle.ButtonPressed = _hud.HitFeedback.HitEffectsEnabled;
        _shakeToggle.ButtonPressed = _camera.ShakeEnabled;
        // Лямбда вместо метода: обработчик в одну строку (в C++ — лямбда, переданная как std::function).
        _numbersToggle.Toggled += on => _hud.HitFeedback.DamageNumbersEnabled = on;
        _effectsToggle.Toggled += on => _hud.HitFeedback.HitEffectsEnabled = on;
        _shakeToggle.Toggled += on => _camera.ShakeEnabled = on;
    }

    /// <summary>Обычный удар по мишени со стороны героя.</summary>
    public void Hit() => _targetHurtbox.TakeHitDetailed(_hitDamage, _hero.GlobalPosition);

    /// <summary>Критический удар по мишени: крупная надпись другого цвета и крупная вспышка.</summary>
    public void Crit() => _targetHurtbox.TakeHitDetailed(_critDamage, _hero.GlobalPosition, isCritical: true);

    /// <summary>
    /// Удар по герою спереди в поднятый щит: «Блок». Щит поднимается только на этот удар (герой опустит его
    /// в следующем кадре физики, ПКМ не зажата). Частые нажатия пробивают щит: сильная тряска.
    /// </summary>
    public void Block()
    {
        _hero.Shield.Raise();
        _heroHurtbox.TakeHitDetailed(_blockDamage, _hero.GlobalPosition - _hero.GlobalBasis.Z * _sourceDistance);
    }

    /// <summary>Удар по герою сзади, мимо щита: красная цифра и лёгкая тряска.</summary>
    public void HitHero()
    {
        _hero.Shield.Lower();
        _heroHurtbox.TakeHitDetailed(_heroDamage, _hero.GlobalPosition + _hero.GlobalBasis.Z * _sourceDistance);
    }

    /// <summary>Лечит героя: зелёная цифра. Мёртвого оживляет (Restore), это лечением не считается и цифры не даёт.</summary>
    public void HealHero()
    {
        if (_hero.Health.IsDead)
            _hero.Health.Restore();
        else
            _hero.Health.Heal(_heal);
    }

    /// <summary>Удар по площади посоха на мишень: урон по формуле (может выпасть крит), вспышка круга.</summary>
    public void PlaceAreaStrike()
    {
        var strike = _areaStrikeScene.Instantiate<AreaStrike>();
        AddChild(strike);
        strike.Launch(new AreaStrikeLaunch
        {
            Position = new Vector3(_target.GlobalPosition.X, 0f, _target.GlobalPosition.Z),
            Radius = _areaRadius,
            Delay = _areaDelay,
            Damage = _areaDamage,
            WeaponType = WeaponType.Magic,
            TargetHurtboxMask = Layers.EnemyHurtbox,
            AttackerStats = _hero.Stats,
        });
    }

    /// <summary>Сильная тряска, как при смерти босса.</summary>
    public void StrongShake() => _camera.AddShake(_strongShake);
}
