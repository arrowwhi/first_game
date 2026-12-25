namespace Game.Core.Talents;

/// <summary>
/// Правила открытия узлов (DESIGN.md, 6.7), общие для постоянных очков и очков захода: различаются только ранги,
/// которые им передают (у захода — постоянные вместе с временными), и запас свободных очков.
/// </summary>
internal static class TalentRules
{
    /// <summary>Можно ли купить следующий ранг узла; если нельзя — первая причина.</summary>
    /// <param name="tree">Дерево класса.</param>
    /// <param name="chosenBranch">Выбранная ветка группы; <c>null</c> — не выбрана.</param>
    /// <param name="rankOf">Текущий ранг узла по Id.</param>
    /// <param name="freePoints">Свободные очки того слоя, который платит.</param>
    /// <param name="nodeId">Узел.</param>
    // Func<string, int> — как std::function<int(const std::string&)>: слой сам решает, откуда взять ранг.
    public static TalentRefusal Check(TalentTreeSpec tree, string? chosenBranch, Func<string, int> rankOf, int freePoints, string nodeId)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        if (tree.FindNode(nodeId) is not { } node || tree.BranchOf(nodeId) is not { } branch)
            return TalentRefusal.UnknownNode;
        if (branch.ChoiceGroup is not null && branch.Id != chosenBranch)
            return chosenBranch is null ? TalentRefusal.BranchNotChosen : TalentRefusal.OtherBranchChosen;
        if (rankOf(node.Id) >= node.Ranks)
            return TalentRefusal.MaxRank;
        if (node.Tier > TalentNodeSpec.RootTier && rankOf(branch.Root.Id) < 1)
            return TalentRefusal.RootRequired;
        if (node.Tier == TalentNodeSpec.KeystoneTier)
        {
            if (rankOf(branch.MiddleA.Id) < 1 && rankOf(branch.MiddleB.Id) < 1)
                return TalentRefusal.MiddleRequired;
            if (PointsIn(branch, rankOf) < tree.KeystoneBranchPoints)
                return TalentRefusal.BranchPointsRequired;
        }

        return freePoints < node.RankCost ? TalentRefusal.NotEnoughPoints : TalentRefusal.None;
    }

    /// <summary>Сколько очков вложено в ветку при таких рангах.</summary>
    public static int PointsIn(TalentBranchSpec branch, Func<string, int> rankOf) =>
        branch.Nodes.Sum(node => rankOf(node.Id) * node.RankCost);
}
