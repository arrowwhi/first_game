using Game.Core.Progression;

namespace Game.Core.Talents;

/// <summary>
/// Раскладка постоянных очков талантов героя в дереве одного класса (DESIGN.md, 6.7): ранги узлов и выбранная ветка
/// группы (стихия мага). Своя у каждого класса, живёт в <see cref="HeroProfile"/>, меняется в лагере.
/// <para>
/// Очков всего — уровень героя минус один. Число не хранится, а считается от <see cref="HeroLevel"/>: с новым уровнем
/// свободное очко появляется само. <see cref="Changed"/> при этом не приходит, об уровне сообщает
/// <see cref="Progression.HeroLevel.LeveledUp"/>.
/// </para>
/// Отказ в покупке возвращается причиной и ничего не меняет. Исключения — только на ошибки вызова.
/// </summary>
public sealed class TalentLoadout
{
    private readonly HeroLevel _heroLevel;

    // Только узлы с рангом от 1: пустая раскладка — пустой словарь.
    private readonly Dictionary<string, int> _ranks = new(StringComparer.Ordinal);

    /// <summary>Пустая раскладка: ни одного ранга, ветка группы не выбрана.</summary>
    /// <exception cref="ArgumentNullException">Дерево или уровень равны <c>null</c>.</exception>
    public TalentLoadout(TalentTreeSpec tree, HeroLevel heroLevel)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(heroLevel);
        Tree = tree;
        _heroLevel = heroLevel;
        Ranks = _ranks.AsReadOnly();
    }

    /// <summary>Изменились ранги или выбранная ветка. Приходит один раз, после всего изменения.</summary>
    public event Action? Changed;

    public TalentTreeSpec Tree { get; }

    /// <summary>
    /// Выбранная ветка группы (у мага — стихия); <c>null</c> — ещё не выбрана или в дереве нет веток на выбор.
    /// </summary>
    public string? ChosenBranch { get; private set; }

    /// <summary>Ранги узлов, у которых взят хотя бы один: Id → ранг. Только для чтения, видит изменения.</summary>
    public IReadOnlyDictionary<string, int> Ranks { get; }

    /// <summary>Всего постоянных очков: уровень героя минус один.</summary>
    public int TotalPoints => _heroLevel.Level - 1;

    /// <summary>Сколько очков вложено.</summary>
    public int SpentPoints => Tree.Branches.Sum(branch => TalentRules.PointsIn(branch, Rank));

    /// <summary>Сколько очков свободно.</summary>
    public int FreePoints => TotalPoints - SpentPoints;

    /// <summary>Ничего не вложено и ветка не выбрана: в сохранение такая раскладка не пишется.</summary>
    public bool IsEmpty => _ranks.Count == 0 && ChosenBranch is null;

    /// <summary>Постоянный ранг узла; 0 — не взят или узла нет в дереве.</summary>
    public int Rank(string nodeId) => _ranks.GetValueOrDefault(nodeId);

    /// <summary>Сколько постоянных очков вложено в ветку.</summary>
    /// <exception cref="ArgumentException">Ветки нет в дереве.</exception>
    public int PointsIn(string branchId) => TalentRules.PointsIn(RequireBranch(branchId), Rank);

    /// <summary>Можно ли купить следующий ранг узла; <see cref="TalentRefusal.None"/> — можно. Ничего не меняет.</summary>
    public TalentRefusal CheckBuy(string nodeId) => TalentRules.Check(Tree, ChosenBranch, Rank, FreePoints, nodeId);

    /// <summary>Покупает следующий ранг узла. Возвращает <see cref="TalentRefusal.None"/> или причину отказа.</summary>
    public TalentRefusal TryBuy(string nodeId)
    {
        TalentRefusal refusal = CheckBuy(nodeId);
        if (refusal != TalentRefusal.None)
            return refusal;
        _ranks[nodeId] = Rank(nodeId) + 1;
        Changed?.Invoke();
        return TalentRefusal.None;
    }

    /// <summary>
    /// Полный бесплатный сброс: все очки снова свободны, выбранная ветка группы остаётся (сменить её можно отдельно).
    /// Возвращает, сколько очков вернулось; 0 — возвращать нечего, события нет.
    /// </summary>
    public int Reset()
    {
        int returned = SpentPoints;
        if (returned == 0)
            return 0;
        _ranks.Clear();
        Changed?.Invoke();
        return returned;
    }

    /// <summary>
    /// Выбирает ветку группы (стихию мага), первый раз или вместо прежней. Бесплатно; очки из прежней ветки
    /// возвращаются, остальные ветки не трогаются. Та же ветка ничего не меняет.
    /// </summary>
    /// <returns>Сколько очков вернулось из прежней ветки.</returns>
    /// <exception cref="ArgumentException">Ветки нет в дереве или она не на выбор.</exception>
    public int ChooseBranch(string branchId)
    {
        TalentBranchSpec chosen = RequireBranch(branchId);
        if (chosen.ChoiceGroup is null)
            throw new ArgumentException($"Ветка {branchId} доступна всегда, её не выбирают.", nameof(branchId));
        if (branchId == ChosenBranch)
            return 0;

        int returned = 0;
        if (ChosenBranch is { } previous)
        {
            returned = PointsIn(previous);
            foreach (TalentNodeSpec node in RequireBranch(previous).Nodes)
                _ranks.Remove(node.Id);
        }

        ChosenBranch = branchId;
        Changed?.Invoke();
        return returned;
    }

    /// <summary>
    /// Заменяет раскладку сохранённой. Она приводится к допустимой: ранги покупаются заново по обычным правилам
    /// (ветки в порядке дерева, в ветке — по ярусам), и то, что правила не пускают, не берётся — его очки остаются
    /// свободными. Допустимая раскладка восстанавливается целиком. <see cref="Changed"/> приходит один раз.
    /// </summary>
    /// <param name="chosenBranch">Выбранная ветка группы; <c>null</c>, неизвестная или не на выбор — выбора нет.</param>
    /// <param name="ranks">Ранги по Id узлов. Узлы не из дерева пропускаются.</param>
    /// <returns>Что не вошло: Id узла → сколько рангов потеряно. Пусто — вошло всё.</returns>
    /// <exception cref="ArgumentNullException">Словарь рангов равен <c>null</c>.</exception>
    public IReadOnlyDictionary<string, int> Restore(string? chosenBranch, IReadOnlyDictionary<string, int> ranks)
    {
        ArgumentNullException.ThrowIfNull(ranks);
        // Копия: сюда могли передать Ranks этой же раскладки, а она сейчас очистится.
        var wanted = new Dictionary<string, int>(ranks, StringComparer.Ordinal);
        _ranks.Clear();
        ChosenBranch = chosenBranch is not null && Tree.FindBranch(chosenBranch)?.ChoiceGroup is not null ? chosenBranch : null;

        // По ярусам снизу вверх: к ключевому узлу все очки ветки уже на месте, и допустимая раскладка проходит вся.
        foreach (TalentNodeSpec node in Tree.Branches.SelectMany(branch => branch.Nodes))
        {
            while (Rank(node.Id) < wanted.GetValueOrDefault(node.Id) && CheckBuy(node.Id) == TalentRefusal.None)
                _ranks[node.Id] = Rank(node.Id) + 1;
        }

        Changed?.Invoke();
        return wanted.Where(pair => pair.Value > Rank(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value - Rank(pair.Key), StringComparer.Ordinal);
    }

    private TalentBranchSpec RequireBranch(string branchId) =>
        Tree.FindBranch(branchId)
        ?? throw new ArgumentException($"Ветки {branchId} нет в дереве класса {Tree.HeroClass}.", nameof(branchId));
}
