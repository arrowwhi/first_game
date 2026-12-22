using System.Collections.Generic;
using Game.Core.Stats;
using Godot;

namespace Game.Shared;

/// <summary>
/// Характеристики владельца: держит блок Core (<see cref="StatBlock"/>) и переносит запас здоровья
/// в <see cref="HealthComponent"/>. Блок создаёт владелец вызовом <see cref="Setup"/> в своём _Ready.
/// Скорость бега, скорость атаки и прочее владелец читает из <see cref="Block"/> сам.
/// </summary>
[GlobalClass]
public partial class StatsComponent : Node
{
    /// <summary>
    /// Изменился итог характеристики; аргумент — число <see cref="StatId"/>. Для узлов и GDScript:
    /// код на C# может подписаться прямо на <c>Block.Changed</c>. На <see cref="Setup"/> не приходит.
    /// </summary>
    [Signal] public delegate void StatsChangedEventHandler(int statId);

    /// <summary>Здоровье владельца: его MaxHealth держится равным характеристике MaxHealth. Можно не задавать.</summary>
    [Export] private HealthComponent? _health;

    private bool _isSetUp;

    /// <summary>
    /// Блок характеристик. До <see cref="Setup"/> — нейтральный: правил нет, все характеристики 0.
    /// <see cref="Setup"/> заменяет его рабочим, поэтому на <c>Block.Changed</c> подписываются после Setup.
    /// </summary>
    // { get; private set; } — читать может любой, менять только сам класс (в C++ — публичный геттер без сеттера).
    public StatBlock Block { get; private set; } = new(new StatRules(new Dictionary<StatId, DerivedStatRule>()));

    /// <summary>
    /// Создаёт рабочий блок по правилам и базам основных и ставит владельцу полное здоровье по MaxHealth.
    /// Вызывается один раз, владельцем в _Ready; повторный вызов — ошибка в журнале, блок не меняется.
    /// </summary>
    public void Setup(StatRules rules, float strength, float agility, float intelligence, float endurance)
    {
        if (_isSetUp)
        {
            GD.PushError($"{Name}: Setup уже вызван, повторный вызов пропущен.");
            return;
        }
        _isSetUp = true;

        var block = new StatBlock(rules);
        // Блок ещё ни у кого нет, подписчиков нет: Batch здесь только ради одного пересчёта вместо четырёх.
        // () => { ... } — лямбда; переменные снаружи она видит по ссылке, как [&]{ ... } в C++.
        block.Batch(() =>
        {
            block.SetBase(StatId.Strength, strength);
            block.SetBase(StatId.Agility, agility);
            block.SetBase(StatId.Intelligence, intelligence);
            block.SetBase(StatId.Endurance, endurance);
        });
        Block = block;

        // Блок принадлежит компоненту и живёт столько же: отписка не нужна.
        Block.Changed += OnBlockChanged;

        if (_health != null)
        {
            _health.MaxHealth = Block.Get(StatId.MaxHealth);
            _health.Restore();
        }
    }

    /// <summary>Итог характеристики по числу <see cref="StatId"/>. Для GDScript и отладочной панели. Неизвестное число — 0 и ошибка.</summary>
    public float GetStat(int statId)
    {
        if (!System.Enum.IsDefined((StatId)statId))
        {
            GD.PushError($"{Name}: нет характеристики с числом {statId}.");
            return 0f;
        }
        return Block.Get((StatId)statId);
    }

    /// <summary>База основной характеристики (без модификаторов) по её числу (1–4). Для GDScript. Не основная — 0 и ошибка.</summary>
    public float GetPrimaryBase(int statId)
    {
        var id = (StatId)statId;
        if (!id.IsPrimary())
        {
            GD.PushError($"{Name}: {statId} не основная характеристика (нужно 1–4).");
            return 0f;
        }
        return Block.GetBase(id);
    }

    /// <summary>Задаёт базу основной характеристики по её числу (1–4). Для GDScript и отладочной панели.</summary>
    public void SetPrimaryBase(int statId, float value)
    {
        var id = (StatId)statId;
        if (!id.IsPrimary())
        {
            GD.PushError($"{Name}: {statId} не основная характеристика (нужно 1–4).");
            return;
        }
        Block.SetBase(id, value);
    }

    private void OnBlockChanged(StatId id)
    {
        if (id == StatId.MaxHealth && _health != null)
            _health.SetMaxHealth(Block.Get(StatId.MaxHealth));

        EmitSignalStatsChanged((int)id);
    }
}
