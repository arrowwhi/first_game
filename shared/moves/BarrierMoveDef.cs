using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Stats;
using Godot;

namespace Game.Shared;

/// <summary>
/// Приём мага: барьер (DESIGN.md, 6.6). Нажатие ПКМ — на <see cref="Duration"/> с сфера вокруг героя поглощает урон
/// с любой стороны, включая удары по площади. Предел поглощения — характеристика BarrierCapacity героя (от Интеллекта,
/// правило в data/stats/hero_stat_rules.tres рядом с прочностью щита). В Core уходит через <see cref="ToSpec"/>
/// как <see cref="BarrierRules"/>.
/// </summary>
[GlobalClass]
public partial class BarrierMoveDef : HeroMoveDef
{
    /// <summary>Сколько секунд держится барьер.</summary>
    [Export] public float Duration { get; set; } = 2f;

    /// <summary>Сколько маны стоит поднятие. Маны не хватает — барьер не поднимается и мана не тратится.</summary>
    [Export] public float ManaCost { get; set; } = 15f;

    /// <summary>Перезарядка, с: отсчёт с поднятия.</summary>
    [Export] public float Cooldown { get; set; } = 6f;

    /// <summary>Предел барьера читается из BarrierCapacity героя (features/player/moves/Barrier.cs).</summary>
    public override IReadOnlyList<StatId> UsedStats => [StatId.BarrierCapacity];

    /// <summary>Запись для Core. Неверные числа — исключение ArgumentOutOfRangeException из BarrierRules.</summary>
    public BarrierRules ToSpec() => new(Duration, ManaCost, Cooldown);
}
