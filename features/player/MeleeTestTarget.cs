using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Player;

/// <summary>
/// Мишень тестовой сцены удара: показывает своё здоровье надписью над собой.
/// Характеристики берёт из правил врагов; добавочная броня вешается модификатором.
/// </summary>
public partial class MeleeTestTarget : Node3D
{
    [Export] private HealthComponent _health = null!;
    [Export] private StatsComponent _stats = null!;
    [Export] private Label3D _label = null!;

    /// <summary>Правила характеристик мишени. Без них мишень без брони.</summary>
    [Export] private StatRulesDef? _statRules;

    /// <summary>Броня сверх правил: прибавка к характеристике Armor.</summary>
    [Export] private float _extraArmor;

    public override void _Ready()
    {
        if (_statRules != null)
            _stats.Setup(_statRules.ToSpec(), 0f, 0f, 0f, 0f);
        if (_extraArmor != 0f)
            _stats.Block.AddModifier(new Modifier(StatId.Armor, ModifierKind.Flat, _extraArmor, this));

        // Компонент — дочерний узел мишени и живёт столько же: отписка не нужна.
        _health.HealthChanged += OnHealthChanged;
        OnHealthChanged(_health.Current, _health.MaxHealth);
    }

    private void OnHealthChanged(float current, float max)
    {
        // $"..." — интерполяция строк, как std::format в C++20, только выражения пишутся прямо в скобках.
        _label.Text = $"{current:0}/{max:0}  броня {_stats.Block.Get(StatId.Armor):0}";
    }
}
