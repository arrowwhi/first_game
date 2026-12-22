using Game.Enemies;
using Game.Hud;
using Game.Player;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена щита: герой, две турели (спереди и сзади), скелет для ближнего боя и HUD с полоской щита
/// и слотами оружия.
/// Отладочные клавиши стреляют турелями, ставят скелета перед героем и оживляют героя. В игру не входит.
/// </summary>
public partial class ShieldTest : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private HudRoot _hud = null!;
    [Export] private TestTurret _frontTurret = null!;
    [Export] private TestTurret _backTurret = null!;

    /// <summary>Скелет для проверки ближнего боя. До клавиши M выключен и стоит в стороне.</summary>
    [Export] private Enemy _skeleton = null!;

    /// <summary>Отладочная панель (F3 или `): например, менять Силу и смотреть на максимум прочности.</summary>
    [Export] private DebugPanel _debugPanel = null!;

    /// <summary>На каком расстоянии перед героем встаёт скелет, м: ближе дальности его удара (1,4 м).</summary>
    [Export] private float _skeletonDistance = 1.2f;

    public override void _Ready()
    {
        // Дети уже прошли _Ready: герой, турели, скелет и HUD готовы.
        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        // Строка слотов: видно, что в руках. Щит работает только с мечом.
        _hud.SetupWeapons(_hero);
        // Скелет выключен в сцене (process_mode = Disabled), цель ему даём сразу.
        _skeleton.Setup(_hero);
        _debugPanel.Setup(_hero.Stats, _hero);
    }

    // Отладочная сцена: клавиши проверяются напрямую, без действий ввода из project.godot.
    // F, G, T, M, R не заняты ни одним действием.
    public override void _UnhandledInput(InputEvent @event)
    {
        // is с шаблоном — проверка типа и полей в одном выражении, как dynamic_cast плюс if в C++.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.F:
                _frontTurret.Fire();
                break;
            case Key.G:
                _backTurret.Fire();
                break;
            case Key.T:
                ToggleAutoFire();
                break;
            case Key.M:
                PlaceSkeletonInFront();
                break;
            case Key.R:
                _hero.Health.Restore();
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>Включает или выключает стрельбу обеих турелей.</summary>
    public void ToggleAutoFire()
    {
        bool on = !_frontTurret.AutoFire;
        _frontTurret.AutoFire = on;
        _backTurret.AutoFire = on;
    }

    /// <summary>Ставит скелета перед героем (по его взгляду) и включает: скелет сразу начинает бить.</summary>
    public void PlaceSkeletonInFront()
    {
        Vector3 forward = -_hero.GlobalBasis.Z;
        _skeleton.GlobalPosition = _hero.GlobalPosition + forward * _skeletonDistance;
        _skeleton.ProcessMode = ProcessModeEnum.Inherit;
    }
}
