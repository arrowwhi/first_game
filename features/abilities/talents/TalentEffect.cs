using Game.Core.Talents;

namespace Game.Abilities;

/// <summary>
/// Эффект одного узла дерева талантов в одном заходе: то, что узел делает с героем и с боем. Обычный объект C#,
/// не узел сцены. Создаёт и ведёт его <see cref="RunTalentEffects"/>: ранг приходит через <see cref="SetRank"/>,
/// постоянный вместе с временным, и при покупке в перерыве тоже.
/// </summary>
/// <remarks>
/// Эффект действует (<see cref="IsActive"/>), пока ранг не ноль и контроллер способностей в дереве сцены. Всё, что
/// наследник вешает на героя и на события, он вешает в <see cref="OnEnabled"/> и снимает в <see cref="OnDisabled"/>;
/// новые числа (ранг вырос, другой узел поменял число) — <see cref="OnNumbersChanged"/>. Числа берутся через
/// <see cref="Value"/> в момент использования, копий эффект не держит.
/// </remarks>
public abstract class TalentEffect
{
    private bool _attached;

    /// <summary>Числа узла с переменами от других узлов.</summary>
    public TalentNodeValues Values { get; private set; } = null!;

    /// <summary>Итоговый ранг узла; 0 — не взят.</summary>
    public int Rank { get; private set; }

    /// <summary>Действует ли эффект сейчас.</summary>
    public bool IsActive => _attached && Rank > 0;

    protected AbilityContext Context { get; private set; } = null!;

    /// <summary>Отдаёт контекст захода и узел. Один раз, сразу после создания.</summary>
    public void Bind(AbilityContext context, TalentNodeSpec node)
    {
        Context = context;
        Values = new TalentNodeValues(node);
    }

    /// <summary>Новый итоговый ранг. С нуля эффект включается, до нуля — выключается.</summary>
    public void SetRank(int rank)
    {
        if (rank == Rank)
            return;
        bool was = IsActive;
        if (was && rank <= 0)
            OnDisabled();
        Rank = rank;
        if (!IsActive)
            return;
        if (was)
            OnNumbersChanged();
        else
            OnEnabled();
    }

    public void Attach()
    {
        if (_attached)
            return;
        _attached = true;
        if (IsActive)
            OnEnabled();
    }

    public void Detach()
    {
        if (IsActive)
            OnDisabled();
        _attached = false;
    }

    /// <summary>Другой узел поменял <see cref="Values"/>.</summary>
    public void NotifyValuesChanged()
    {
        if (IsActive)
            OnNumbersChanged();
    }

    /// <summary>Физический кадр захода, пока эффект действует. На паузе не приходит.</summary>
    public void Tick(float dt)
    {
        if (IsActive)
            OnTick(dt);
    }

    /// <summary>Число узла на нынешнем ранге. Только у взятого узла.</summary>
    protected float Value(string name) => Values.Get(name, Rank);

    /// <summary>Подписаться и повесить модификаторы.</summary>
    protected abstract void OnEnabled();

    /// <summary>Отписаться и снять модификаторы. Герой может быть уже удалён.</summary>
    protected abstract void OnDisabled();

    /// <summary>Числа изменились, пока эффект действует. Нужен тем, кто что-то повесил по прежним числам.</summary>
    protected virtual void OnNumbersChanged()
    {
    }

    protected virtual void OnTick(float dt)
    {
    }
}
