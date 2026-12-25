namespace Game.Core.Talents;

/// <summary>
/// Дерево талантов одного класса (DESIGN.md, 6.7): ветки и общие числа правил. Раскладку очков держит
/// <see cref="TalentLoadout"/> (постоянные очки) и <see cref="RunTalents"/> (очки захода), само дерево не меняется.
/// </summary>
public sealed class TalentTreeSpec
{
    private readonly TalentBranchSpec[] _branches;

    // Узел → его ветка: по Id узла из сохранения или интерфейса ветку искать не нужно.
    private readonly Dictionary<string, (TalentBranchSpec Branch, TalentNodeSpec Node)> _nodes = new(StringComparer.Ordinal);

    /// <param name="heroClass">Id класса. Не пустой.</param>
    /// <param name="branches">Ветки в порядке показа. Не пустой; Id веток и узлов по всему дереву не повторяются.</param>
    /// <param name="keystoneBranchPoints">Сколько очков нужно вложить в ветку, чтобы открылся её ключевой узел.</param>
    /// <param name="runExperiencePerPoint">Сколько опыта захода (до множителя ступени) даёт одно временное очко.</param>
    /// <exception cref="ArgumentNullException">Id, список или ветка равны <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Порог или опыт меньше 1.</exception>
    /// <exception cref="ArgumentException">
    /// Веток нет, Id повторяются, групп выбора больше одной, в группе одна ветка или порог ключевого узла не набрать
    /// остальными узлами ветки.
    /// </exception>
    public TalentTreeSpec(string heroClass, IEnumerable<TalentBranchSpec> branches, int keystoneBranchPoints, int runExperiencePerPoint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(heroClass);
        ArgumentNullException.ThrowIfNull(branches);
        ArgumentOutOfRangeException.ThrowIfLessThan(keystoneBranchPoints, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(runExperiencePerPoint, 1);

        _branches = branches.ToArray();
        if (_branches.Length == 0)
            throw new ArgumentException($"В дереве класса {heroClass} нет веток.", nameof(branches));
        var branchIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (TalentBranchSpec branch in _branches)
        {
            if (branch is null)
                throw new ArgumentNullException(nameof(branches), $"В дереве класса {heroClass} пустая ветка.");
            if (!branchIds.Add(branch.Id))
                throw new ArgumentException($"Ветка {branch.Id} встречается в дереве класса {heroClass} дважды.", nameof(branches));
            int beforeKeystone = branch.TotalCost - branch.Keystone.TotalCost;
            if (beforeKeystone < keystoneBranchPoints)
                throw new ArgumentException(
                    $"Ветка {branch.Id}: до ключевого узла можно вложить {beforeKeystone} очков, а нужно {keystoneBranchPoints}.", nameof(branches));
            foreach (TalentNodeSpec node in branch.Nodes)
            {
                if (!_nodes.TryAdd(node.Id, (branch, node)))
                    throw new ArgumentException($"Узел {node.Id} встречается в дереве класса {heroClass} дважды.", nameof(branches));
            }
        }

        // Раскладка помнит одну выбранную ветку, поэтому группа в дереве не больше одной.
        string[] groups = _branches.Select(branch => branch.ChoiceGroup).OfType<string>().ToArray();
        if (groups.Distinct(StringComparer.Ordinal).Count() > 1)
            throw new ArgumentException($"В дереве класса {heroClass} больше одной группы выбора.", nameof(branches));
        if (groups.Length == 1)
            throw new ArgumentException($"В группе выбора {groups[0]} класса {heroClass} одна ветка: выбирать не из чего.", nameof(branches));

        HeroClass = heroClass;
        KeystoneBranchPoints = keystoneBranchPoints;
        RunExperiencePerPoint = runExperiencePerPoint;
    }

    /// <summary>Id класса (<c>HeroClassDef.Id</c>).</summary>
    public string HeroClass { get; }

    /// <summary>Все ветки в порядке данных, в том числе взаимоисключающие. Только для чтения.</summary>
    public IReadOnlyList<TalentBranchSpec> Branches => _branches;

    /// <summary>Сколько очков в ветке открывают её ключевой узел.</summary>
    public int KeystoneBranchPoints { get; }

    /// <summary>Сколько опыта захода даёт одно временное очко.</summary>
    public int RunExperiencePerPoint { get; }

    /// <summary>Есть ли ветки на выбор (стихии мага).</summary>
    public bool HasChoice => _branches.Any(branch => branch.ChoiceGroup is not null);

    /// <summary>Ветка по Id; <c>null</c> — такой нет.</summary>
    public TalentBranchSpec? FindBranch(string branchId) => _branches.FirstOrDefault(branch => branch.Id == branchId);

    /// <summary>Ветка по Id, которая обязана быть в дереве.</summary>
    /// <exception cref="ArgumentException">Ветки нет в дереве.</exception>
    internal TalentBranchSpec RequireBranch(string branchId) =>
        FindBranch(branchId) ?? throw new ArgumentException($"Ветки {branchId} нет в дереве класса {HeroClass}.", nameof(branchId));

    /// <summary>Узел по Id; <c>null</c> — такого нет.</summary>
    public TalentNodeSpec? FindNode(string nodeId) => _nodes.TryGetValue(nodeId, out var found) ? found.Node : null;

    /// <summary>Ветка, в которой стоит узел; <c>null</c> — такого узла нет.</summary>
    public TalentBranchSpec? BranchOf(string nodeId) => _nodes.TryGetValue(nodeId, out var found) ? found.Branch : null;

    /// <summary>
    /// Ветки, в которые можно вкладывать очки при выбранной ветке группы: общие и выбранная, в порядке данных.
    /// <c>null</c> — выбора ещё не было, из группы нет ни одной.
    /// </summary>
    public IEnumerable<TalentBranchSpec> AvailableBranches(string? chosenBranch) =>
        _branches.Where(branch => branch.ChoiceGroup is null || branch.Id == chosenBranch);
}
