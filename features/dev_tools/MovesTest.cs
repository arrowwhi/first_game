using Game.Enemies;
using Game.Hud;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена приёмов на ПКМ (шаг 13): герой, две турели (спереди и сзади), стена, скелет и HUD с полосками щита,
/// переката, барьера и маны. Клавиши 1, 2, 3 ставят герою приём (блок щитом, перекат, барьер), H ставит удар
/// по площади под героя. В игру не входит.
/// </summary>
public partial class MovesTest : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private HudRoot _hud = null!;
    [Export] private TestTurret _frontTurret = null!;
    [Export] private TestTurret _backTurret = null!;

    /// <summary>Скелет: стоит выключенным, его тело — препятствие для проверки «перекат сквозь врага».</summary>
    [Export] private Enemy _skeleton = null!;

    [Export] private DebugPanel _debugPanel = null!;

    [Export] private HeroMoveDef _shieldMove = null!;
    [Export] private HeroMoveDef _dodgeMove = null!;
    [Export] private HeroMoveDef _barrierMove = null!;

    /// <summary>Приём героя при запуске сцены (по умолчанию барьер).</summary>
    [Export] private int _startMove = 3;

    /// <summary>Посох, который бьёт по площади под героя (клавиша H): создаётся сценой, бьёт зону героя.</summary>
    [Export] private PackedScene _staffScene = null!;
    [Export] private WeaponDef _staffDef = null!;
    [Export] private Vector3 _staffOffset = new(5f, 0f, 0f);

    private MagicWeapon? _staff;

    /// <summary>Посох для ударов по площади (проверки зовут его TryAttackAt).</summary>
    public MagicWeapon? Staff => _staff;

    public override void _Ready()
    {
        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        _hud.SetupDodgeRoll(_hero.DodgeRoll);
        _hud.SetupBarrier(_hero.Barrier);
        _hud.SetupMana(_hero.Mana);
        _hud.SetupWeapons(_hero);
        _skeleton.Setup(_hero);
        _debugPanel.Setup(_hero.Stats, _hero);
        SelectMove(_startMove);

        // Setup до добавления в дерево: _Ready оружия второй раз его не позовёт.
        _staff = _staffScene.Instantiate<MagicWeapon>();
        _staff.Name = "Staff";
        _staff.Setup(_staffDef);
        _staff.TargetHurtboxMask = Layers.HeroHurtbox;
        AddChild(_staff);
        _staff.GlobalPosition = _hero.GlobalPosition + _staffOffset;
    }

    /// <summary>Ставит герою приём: 1 — блок щитом, 2 — перекат, 3 — барьер, другое — без приёма.</summary>
    public void SelectMove(int number)
    {
        _hero.SetupMove(number switch
        {
            1 => _shieldMove,
            2 => _dodgeMove,
            3 => _barrierMove,
            _ => null,
        });
    }

    /// <summary>Удар по площади посоха с центром под героем. false — посох отказал (перезарядка).</summary>
    public bool StrikeAtHero()
    {
        if (_staff == null)
            return false;
        Vector3 floor = _hero.GlobalPosition;
        floor.Y = 0f;
        _staff.GlobalPosition = floor + _staffOffset;
        return _staff.TryAttackAt(floor + Vector3.Up * _hero.AimPlaneHeight, floor);
    }

    // Отладочная сцена: клавиши проверяются напрямую, без действий ввода из project.godot.
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.Key1:
                SelectMove(1);
                break;
            case Key.Key2:
                SelectMove(2);
                break;
            case Key.Key3:
                SelectMove(3);
                break;
            case Key.F:
                _frontTurret.Fire();
                break;
            case Key.G:
                _backTurret.Fire();
                break;
            case Key.T:
                bool on = !_frontTurret.AutoFire;
                _frontTurret.AutoFire = on;
                _backTurret.AutoFire = on;
                break;
            case Key.H:
                StrikeAtHero();
                break;
            case Key.R:
                _hero.Health.Restore();
                _hero.Mana.Refill();
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }
}
