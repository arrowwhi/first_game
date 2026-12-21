using Game.Shared;
using Godot;

namespace Game.Player;

/// <summary>Мишень тестовой сцены удара: показывает своё здоровье надписью над собой.</summary>
public partial class MeleeTestTarget : Node3D
{
    [Export] private HealthComponent _health = null!;
    [Export] private Label3D _label = null!;

    public override void _Ready()
    {
        // Компонент — дочерний узел мишени и живёт столько же: отписка не нужна.
        _health.HealthChanged += OnHealthChanged;
        OnHealthChanged(_health.Current, _health.MaxHealth);
    }

    private void OnHealthChanged(float current, float max)
    {
        // $"..." — интерполяция строк, как std::format в C++20, только выражения пишутся прямо в скобках.
        _label.Text = $"{current:0}/{max:0}";
    }
}
