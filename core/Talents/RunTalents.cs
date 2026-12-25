namespace Game.Core.Talents;

/// <summary>
/// Временные очки талантов одного захода (DESIGN.md, 6.7). Опыт захода даёт очки, они тратятся в то же дерево поверх
/// постоянной раскладки по тем же правилам: корень или узлы второго яруса, взятые постоянными очками, открывают узлы
/// и здесь. Объект живёт один заход и выбрасывается вместе с ним: постоянная раскладка о нём не знает и не меняется.
/// <para>
/// Постоянную раскладку заход читает, но наружу не отдаёт: через этот объект её нельзя ни сбросить, ни сменить в ней
/// стихию. Временные ранги прежней стихии остались бы в чужой ветке и занимали очки захода. Разрешено одно —
/// первый выбор ветки группы (<see cref="TryChooseBranch"/>): новый маг впервые открывает дерево в перерыве.
/// </para>
/// <para>
/// Отсюда же берут ранги эффекты узлов: <see cref="Rank"/> сейчас и <see cref="RankChanged"/> при покупке.
/// </para>
/// </summary>
public sealed class RunTalents : ITalentState
{
    private readonly TalentLoadout _permanent;
    private readonly Dictionary<string, int> _ranks = new(StringComparer.Ordinal);

    /// <summary>Начало захода: опыта и временных рангов нет.</summary>
    /// <param name="permanent">Постоянная раскладка класса, с которым герой вошёл в заход.</param>
    /// <exception cref="ArgumentNullException">Раскладка равна <c>null</c>.</exception>
    public RunTalents(TalentLoadout permanent)
    {
        ArgumentNullException.ThrowIfNull(permanent);
        _permanent = permanent;
        Ranks = _ranks.AsReadOnly();
    }

    /// <summary>Изменился опыт захода (и, возможно, число очков).</summary>
    public event Action? ExperienceChanged;

    /// <summary>Опыт дал новые временные очки: сколько. Приходит после <see cref="ExperienceChanged"/>.</summary>
    public event Action<int>? PointsGained;

    /// <summary>
    /// Изменился итоговый ранг узла: Id и новый <see cref="Rank"/>. Для эффектов узлов; приходит раньше
    /// <see cref="Changed"/>. О рангах, взятых до захода, события нет: их читают через <see cref="Rank"/>.
    /// </summary>
    public event Action<string, int>? RankChanged;

    /// <summary>Куплен временный ранг или выбрана ветка группы. Для интерфейса.</summary>
    public event Action? Changed;

    public TalentTreeSpec Tree => _permanent.Tree;

    /// <summary>Выбранная ветка группы из постоянной раскладки; <c>null</c> — не выбрана или выбирать не из чего.</summary>
    public string? ChosenBranch => _permanent.ChosenBranch;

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

    /// <summary>Постоянный ранг узла, с которым герой вошёл в заход.</summary>
    public int PermanentRank(string nodeId) => _permanent.Rank(nodeId);

    /// <summary>Сколько очков вложено в ветку, постоянных и временных вместе.</summary>
    /// <exception cref="ArgumentException">Ветки нет в дереве.</exception>
    public int PointsIn(string branchId) => TalentRules.PointsIn(Tree.RequireBranch(branchId), Rank);

    /// <summary>Итоговый ранг узла: постоянный плюс временный, не выше числа рангов. По нему работают эффекты.</summary>
    public int Rank(string nodeId) =>
        Math.Min(PermanentRank(nodeId) + RunRank(nodeId), Tree.FindNode(nodeId)?.Ranks ?? 0);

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
        if (gained > 0)
            PointsGained?.Invoke(gained);
        return gained;
    }

    /// <summary>Можно ли купить следующий ранг узла за временные очки. Ничего не меняет.</summary>
    public TalentRefusal CheckBuy(string nodeId) =>
        TalentRules.Check(Tree, ChosenBranch, Rank, FreePoints, nodeId);

    /// <summary>Покупает следующий ранг узла. Возвращает <see cref="TalentRefusal.None"/> или причину отказа.</summary>
    public TalentRefusal TryBuy(string nodeId)
    {
        TalentRefusal refusal = CheckBuy(nodeId);
        if (refusal != TalentRefusal.None)
            return refusal;
        _ranks[nodeId] = RunRank(nodeId) + 1;
        RankChanged?.Invoke(nodeId, Rank(nodeId));
        Changed?.Invoke();
        return TalentRefusal.None;
    }

    /// <summary>
    /// Первый выбор ветки группы (стихии мага). Он постоянный: записывается в раскладку профиля и остаётся после захода.
    /// </summary>
    /// <returns><c>false</c> — ветка уже выбрана, ничего не изменилось: сменить стихию можно только в лагере.</returns>
    /// <exception cref="ArgumentException">Ветки нет в дереве или она не на выбор.</exception>
    public bool TryChooseBranch(string branchId)
    {
        if (ChosenBranch is not null)
            return false;
        _permanent.ChooseBranch(branchId);
        Changed?.Invoke();
        return true;
    }
}
