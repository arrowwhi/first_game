using Game.Shared;
using Godot;

namespace Game.Hud;

/// <summary>
/// Тестовая сцена HUD: клавишами снимает и лечит здоровье, по просьбе HUD перезагружает сцену.
/// Заменяет корень будущей игровой сцены (на шаге 3 — RunController).
/// </summary>
public partial class HudTest : Node
{
    // null! — «здесь будет не null»: значение подставит редактор из .tscn до _Ready.
    // Без ! компилятор ругался бы на неинициализированную ссылку (в C++ такой проверки нет вовсе).
    [Export] private HealthComponent _health = null!;
    [Export] private HudRoot _hud = null!;

    [Export] private float _damagePerPress = 15f;
    [Export] private float _healPerPress = 10f;

    public override void _Ready()
    {
        _hud.RestartRequested += OnRestartRequested;
    }

    public override void _ExitTree()
    {
        _hud.RestartRequested -= OnRestartRequested;
    }

    // Отладочная сцена: клавиши проверяются напрямую, без действий ввода из project.godot.
    public override void _UnhandledInput(InputEvent @event)
    {
        // is с шаблоном — проверка типа и полей в одном выражении, как dynamic_cast плюс if в C++.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.D:
                _health.TakeDamage(_damagePerPress);
                break;
            case Key.H:
                _health.Heal(_healPerPress);
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    private void OnRestartRequested()
    {
        GetTree().ReloadCurrentScene();
    }
}
