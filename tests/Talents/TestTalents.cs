using Game.Core.Progression;
using Game.Core.Talents;
using Game.Core.Tests.Progression;
using Game.Core.Tests.Save;

namespace Game.Core.Tests.Talents;

/// <summary>
/// Деревья для тестов, по форме как в данных игры: ветка на 10 очков, у мага две стихии в одной группе и общая ветка.
/// Узлы ветки «x»: x_root (3×1), x_a (2×1), x_b (1×2), x_key (1×3).
/// </summary>
internal static class TestTalents
{
    public const int RunExperience = 350;

    public static readonly TalentTreeSpec Warrior = new(ClassIds.Warrior, [Branch("blood"), Branch("rage")], 5, RunExperience);

    public static readonly TalentTreeSpec Mage = new(ClassIds.Mage,
        [Branch("fire", "element"), Branch("ice", "element"), Branch("arcane")], 5, RunExperience);

    /// <summary>Правила с тремя классами: у воина и мага дерево есть, у лучника нет.</summary>
    public static readonly ProfileRules Rules = new(SaveTestData.Stats, SaveTestData.Levels, SaveTestData.Difficulty, 6,
        [WithTree(TestClasses.Warrior, Warrior), TestClasses.Archer, WithTree(TestClasses.Mage, Mage)],
        ClassIds.Warrior, TestClasses.OwnChance);

    public static TalentBranchSpec Branch(string id, string? group = null) => new(id,
        new TalentNodeSpec($"{id}_root", 1, 3, 1),
        new TalentNodeSpec($"{id}_a", 2, 2, 1),
        new TalentNodeSpec($"{id}_b", 2, 1, 2),
        new TalentNodeSpec($"{id}_key", 3, 1, 3), group);

    /// <summary>Уровень героя с заданным числом очков талантов.</summary>
    public static HeroLevel LevelWithPoints(int points)
    {
        var level = new HeroLevel(SaveTestData.Levels);
        GivePoints(level, points);
        return level;
    }

    public static void GivePoints(HeroLevel level, int points)
    {
        for (int i = 0; i < points; i++)
            level.AddExperience(level.ExperienceToNext);
    }

    public static TalentLoadout Loadout(TalentTreeSpec tree, int points) => new(tree, LevelWithPoints(points));

    public static void Buy(TalentLoadout loadout, params string[] nodes)
    {
        foreach (string node in nodes)
            Assert.Equal(TalentRefusal.None, loadout.TryBuy(node));
    }

    private static HeroClassSpec WithTree(HeroClassSpec spec, TalentTreeSpec tree) =>
        new(spec.Class, spec.HasShieldSlot, spec.StartingItems, talents: tree);
}
