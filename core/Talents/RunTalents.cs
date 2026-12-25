namespace Game.Core.Talents;

/// <summary>
/// Временные очки талантов одного захода (DESIGN.md, 6.7). Опыт захода даёт очки, они тратятся в то же дерево поверх
/// постоянной раскладки по тем же правилам: корень или узлы второго яруса, взятые постоянными очками, открывают узлы
/// и здесь. Объект живёт один заход и выбрасывается вместе с ним: постоянная раскладка о нём не знает и не меняется.
/// <para>
/// Постоянную раскладку заход читает как есть. Во время захода в ней разрешено только первый раз выбрать ветку группы
/// (новый маг впервые открывает дерево в перерыве): сброс и смена стихии — дело лагеря, купленное за временные очки
/// они не пересчитывают.
/// </para>
/// </summary>
public sealed class RunTalents
{
    private readonly Dictionary<string, int> _ranks = new(StringComparer.Ordinal);

    /// <summary>Начало захода: опыта и временных рангов нет.</summary>
    /// <param name="permanent">Постоянная раскладка класса, с которым герой вошёл в заход.</param>
    /// <exception cref="ArgumentNullException">Раскладка равна <c>null</c>.</exception>
    public RunTalents(TalentLoadout permanent)
    {
        ArgumentNullException.ThrowIfNull(permanent);
        Permanent = permanent;
        Ranks = _ranks.AsReadOnly();
    }

    /// <summary>Изменился опыт захода (и, возможно, число очков).</summary>
    public event Action? ExperienceChanged;

    /// <summary>Куплен временный ранг.</summary>
    public event Action? Changed;

    public TalentLoadout Permanent { get; }

    public TalentTreeSpec Tree => Permanent.Tree;

    /// <summary>Весь опыт, собранный за заход, до множителя ступени.</summary>
    // long: бесконечный заход не должен упереться в предел int.
    public long Experience { get; private set; }

    /// <summary>Опыт к следующему очку: от 0 до <see cref="TalentTreeSpec.RunExperiencePerPoint"/>, не включая.</summary>
    public int ExperienceIntoPoint => (int)(Experience % Tree.RunExperiencePerPoint);

    /// <summary>Сколько временных очков дал заход.</summary>
    public int TotalPoints => (int)Math.Min(int.MaxValue, Experience / Tree.RunExperiencePerPoint);

    /// <summary>Сколько временных очков вложено.</summary>
    public int SpentPoints => Tree.Branches.Sum(branch => TalentRules.PointsIn(branch, RunRank));

    /// <summary>Сколько временных очков свободно. Постоянные свободные очки в заходе не тратятся.</summary>
    public int FreePoints => TotalPoints - SpentPoints;

    /// <summary>Временные ранги: Id → ранг, только узлы с рангом от 1. Только для чтения, видит изменения.</summary>
    public IReadOnlyDictionary<string, int> Ranks { get; }

    /// <summary>Временный ранг узла; 0 — не взят.</summary>
    public int RunRank(string nodeId) => _ranks.GetValueOrDefault(nodeId);

    /// <summary>Итоговый ранг узла: постоянный плюс временный, не выше числа рангов. По нему работают эффекты.</summary>
    public int Rank(string nodeId) =>
        Math.Min(Permanent.Rank(nodeId) + RunRank(nodeId), Tree.FindNode(nodeId)?.Ranks ?? 0);

    /// <summary>Начисляет опыт захода. Возвращает, сколько новых очков он дал.</summary>
    /// <param name="amount">Опыт до множителя ступени: на высокой ступени очков столько же.</param>
    /// <exception cref="ArgumentOutOfRangeException">Опыт отрицательный.</exception>
    public int AddExperience(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (amount == 0)
            return 0;
        int before = TotalPoints;
        Experience += amount;
        int gained = TotalPoints - before;
        ExperienceChanged?.Invoke();
        return gained;
    }

    /// <summary>Можно ли купить следующий ранг узла за временные очки. Ничего не меняет.</summary>
    public TalentRefusal CheckBuy(string nodeId) =>
        TalentRules.Check(Tree, Permanent.ChosenBranch, Rank, FreePoints, nodeId);

    /// <summary>Покупает следующий ранг узла. Возвращает <see cref="TalentRefusal.None"/> или причину отказа.</summary>
    public TalentRefusal TryBuy(string nodeId)
    {
        TalentRefusal refusal = CheckBuy(nodeId);
        if (refusal != TalentRefusal.None)
            return refusal;
        _ranks[nodeId] = RunRank(nodeId) + 1;
        Changed?.Invoke();
        return TalentRefusal.None;
    }
}
