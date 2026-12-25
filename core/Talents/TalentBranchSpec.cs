namespace Game.Core.Talents;

/// <summary>
/// Ветка дерева талантов (DESIGN.md, 6.7): корень, два узла второго яруса и ключевой узел.
/// Ветки с одной <see cref="ChoiceGroup"/> исключают друг друга: у мага это стихии, активна только выбранная.
/// </summary>
public sealed class TalentBranchSpec
{
    private readonly TalentNodeSpec[] _nodes;

    /// <param name="id">Id ветки: выбранную стихию по нему пишет сохранение. Не пустой.</param>
    /// <param name="root">Корень, ярус 1.</param>
    /// <param name="middleA">Первый узел второго яруса.</param>
    /// <param name="middleB">Второй узел второго яруса.</param>
    /// <param name="keystone">Ключевой узел, ярус 3.</param>
    /// <param name="choiceGroup">Группа выбора; <c>null</c> — ветка доступна всегда.</param>
    /// <exception cref="ArgumentNullException">Id или узел равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Пустой Id или группа, узел не своего яруса, Id узлов повторяются.</exception>
    public TalentBranchSpec(string id, TalentNodeSpec root, TalentNodeSpec middleA, TalentNodeSpec middleB,
        TalentNodeSpec keystone, string? choiceGroup = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        RequireTier(id, root, TalentNodeSpec.RootTier, nameof(root));
        RequireTier(id, middleA, TalentNodeSpec.MiddleTier, nameof(middleA));
        RequireTier(id, middleB, TalentNodeSpec.MiddleTier, nameof(middleB));
        RequireTier(id, keystone, TalentNodeSpec.KeystoneTier, nameof(keystone));
        if (choiceGroup is not null && string.IsNullOrWhiteSpace(choiceGroup))
            throw new ArgumentException($"Ветка {id}: группа выбора пустая; без группы нужен null.", nameof(choiceGroup));

        _nodes = [root, middleA, middleB, keystone];
        if (_nodes.DistinctBy(node => node.Id).Count() != _nodes.Length)
            throw new ArgumentException($"В ветке {id} повторяется Id узла.", nameof(root));

        Id = id;
        ChoiceGroup = choiceGroup;
    }

    public string Id { get; }

    /// <summary>Группа выбора; <c>null</c> — ветка доступна всегда.</summary>
    public string? ChoiceGroup { get; }

    /// <summary>Узлы по ярусам: корень, два средних, ключевой. Только для чтения.</summary>
    public IReadOnlyList<TalentNodeSpec> Nodes => _nodes;

    public TalentNodeSpec Root => _nodes[0];

    public TalentNodeSpec MiddleA => _nodes[1];

    public TalentNodeSpec MiddleB => _nodes[2];

    public TalentNodeSpec Keystone => _nodes[3];

    /// <summary>Сколько очков стоит ветка целиком.</summary>
    public int TotalCost => _nodes.Sum(node => node.TotalCost);

    private static void RequireTier(string branch, TalentNodeSpec node, int tier, string parameter)
    {
        ArgumentNullException.ThrowIfNull(node, parameter);
        if (node.Tier != tier)
            throw new ArgumentException($"Ветка {branch}: узел {node.Id} яруса {node.Tier}, а здесь нужен ярус {tier}.", parameter);
    }
}
