using Game.Core.Items;
using Game.Core.Progression;

namespace Game.Core.Tests.Progression;

public class DifficultyTiersTests
{
    private const string Level1 = "level_01";
    private const string Level2 = "level_02";

    private static readonly DifficultyRules Rules = new(Enumerable.Range(1, 3)
        .Select(i => new TierSpec(i, i, new Dictionary<Rarity, float> { [Rarity.Common] = 1f })));

    [Fact]
    public void New_OnlyTierOneUnlocked()
    {
        var tiers = new DifficultyTiers(Rules);

        Assert.Equal(1, tiers.HighestUnlocked(Level1));
        Assert.True(tiers.IsUnlocked(Level1, 1));
        Assert.False(tiers.IsUnlocked(Level1, 2));
        Assert.False(tiers.IsUnlocked(Level1, 0));
        Assert.Equal(1, tiers.HighestOverall);
        Assert.Empty(tiers.HighestByLevel);
    }

    [Fact]
    public void MarkCleared_Highest_UnlocksNext()
    {
        var tiers = new DifficultyTiers(Rules);
        var unlocked = new List<(string, int)>();
        tiers.Unlocked += (id, tier) => unlocked.Add((id, tier));

        Assert.True(tiers.MarkCleared(Level1, 1));

        Assert.Equal(2, tiers.HighestUnlocked(Level1));
        Assert.True(tiers.IsUnlocked(Level1, 2));
        Assert.Equal(new[] { (Level1, 2) }, unlocked);
    }

    [Fact]
    public void MarkCleared_OtherLevelsUnaffected()
    {
        var tiers = new DifficultyTiers(Rules);

        tiers.MarkCleared(Level1, 1);

        Assert.Equal(1, tiers.HighestUnlocked(Level2));
    }

    [Fact]
    public void MarkCleared_OldTier_UnlocksNothing()
    {
        var tiers = new DifficultyTiers(Rules);
        tiers.MarkCleared(Level1, 1);
        tiers.MarkCleared(Level1, 2);
        int events = 0;
        tiers.Unlocked += (_, _) => events++;

        Assert.False(tiers.MarkCleared(Level1, 1));
        Assert.False(tiers.MarkCleared(Level1, 2));

        Assert.Equal(3, tiers.HighestUnlocked(Level1));
        Assert.Equal(0, events);
    }

    [Fact]
    public void MarkCleared_LastTier_UnlocksNothing()
    {
        var tiers = new DifficultyTiers(Rules, new Dictionary<string, int> { [Level1] = 3 });

        Assert.False(tiers.MarkCleared(Level1, 3));

        Assert.Equal(3, tiers.HighestUnlocked(Level1));
    }

    [Fact]
    public void MarkCleared_LockedTier_Throws()
    {
        var tiers = new DifficultyTiers(Rules);

        Assert.Throws<InvalidOperationException>(() => tiers.MarkCleared(Level1, 2));
        Assert.Equal(1, tiers.HighestUnlocked(Level1));
    }

    [Fact]
    public void MarkCleared_TierOutsideRules_Throws()
    {
        var tiers = new DifficultyTiers(Rules);

        Assert.Throws<ArgumentOutOfRangeException>(() => tiers.MarkCleared(Level1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => tiers.MarkCleared(Level1, 4));
        Assert.Throws<ArgumentException>(() => tiers.MarkCleared(" ", 1));
    }

    [Fact]
    public void Restore_FromDictionary()
    {
        var tiers = new DifficultyTiers(Rules, new Dictionary<string, int> { [Level1] = 2, [Level2] = 3 });

        Assert.Equal(2, tiers.HighestUnlocked(Level1));
        Assert.Equal(3, tiers.HighestUnlocked(Level2));
        Assert.Equal(3, tiers.HighestOverall);
        Assert.Equal(1, tiers.HighestUnlocked("level_03"));
    }

    [Fact]
    public void Restore_RoundTrip_ThroughHighestByLevel()
    {
        var tiers = new DifficultyTiers(Rules);
        tiers.MarkCleared(Level1, 1);
        tiers.MarkCleared(Level1, 2);
        tiers.MarkCleared(Level2, 1);

        var restored = new DifficultyTiers(Rules, tiers.HighestByLevel);

        Assert.Equal(3, restored.HighestUnlocked(Level1));
        Assert.Equal(2, restored.HighestUnlocked(Level2));
    }

    [Fact]
    public void Restore_BadValues_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DifficultyTiers(Rules, new Dictionary<string, int> { [Level1] = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DifficultyTiers(Rules, new Dictionary<string, int> { [Level1] = -1 }));
        Assert.Throws<ArgumentException>(() =>
            new DifficultyTiers(Rules, new Dictionary<string, int> { [""] = 1 }));
    }

    [Fact]
    public void Restore_TierAboveMax_ClampedToMax()
    {
        // Сохранение со старого баланса, где ступеней было больше трёх. Обрезается каждая запись отдельно.
        var tiers = new DifficultyTiers(Rules, new Dictionary<string, int> { [Level1] = 5, [Level2] = 2 });

        Assert.Equal(3, tiers.HighestUnlocked(Level1));
        Assert.Equal(2, tiers.HighestUnlocked(Level2));
        Assert.Equal(3, tiers.HighestByLevel[Level1]);
        Assert.Equal(3, tiers.HighestOverall);
        Assert.False(tiers.MarkCleared(Level1, 3));
    }

    [Fact]
    public void Restore_CopiesDictionary()
    {
        var saved = new Dictionary<string, int> { [Level1] = 2 };
        var tiers = new DifficultyTiers(Rules, saved);

        saved[Level1] = 3;

        Assert.Equal(2, tiers.HighestUnlocked(Level1));
        Assert.False(tiers.HighestByLevel is Dictionary<string, int>);
    }
}
