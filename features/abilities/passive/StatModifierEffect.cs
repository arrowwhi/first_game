using Game.Core.Stats;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффект числовой пассивной (<see cref="StatModifierAbilityDef"/>): по модификатору характеристики на каждое взятие.
/// Источник модификаторов — сам эффект: снять их все разом — <c>RemoveBySource(effect)</c>.
/// Что значит характеристика для игры, решает тот, кто её читает (герой, мана, расчёт урона), а не эффект.
/// </summary>
/// <remarks>
/// Отдельный модификатор на каждое взятие, а не один с растущим значением: при замене одного другим максимум здоровья
/// на миг упал бы, и текущее здоровье обрезалось бы (HealthComponent.SetMaxHealth). Прибавка же всегда добавляет
/// разницу к текущему здоровью и мане.
/// </remarks>
public sealed class StatModifierEffect : AbilityEffect
{
    private readonly StatModifierAbilityDef _def;

    public StatModifierEffect(StatModifierAbilityDef def)
        : base(def)
    {
        _def = def;
    }

    protected override void OnTaken(int timesTaken)
    {
        // Ещё не подключён — модификаторы повесит OnAttached сразу за все взятия.
        if (IsAttached)
            Context.Hero.Stats.Block.AddModifier(NewModifier());
    }

    protected override void OnAttached()
    {
        StatBlock block = Context.Hero.Stats.Block;
        // Batch — одна правка: подписчики видят один пересчёт, а не по событию на каждое взятие.
        block.Batch(() =>
        {
            for (int i = 0; i < TimesTaken; i++)
                block.AddModifier(NewModifier());
        });
    }

    protected override void OnDetached()
    {
        // Герой мог быть уже удалён движком (выход из игры): тогда снимать не с кого.
        if (GodotObject.IsInstanceValid(Context.Hero))
            Context.Hero.Stats.Block.RemoveBySource(this);
    }

    private Modifier NewModifier() => new(_def.Stat, _def.ModifierKind, _def.ValuePerTake, this);
}
