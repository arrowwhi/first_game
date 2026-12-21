using Game.Core;

namespace Game.Core.Tests;

/// <summary>Заглушка шага 0: проверяет, что тесты видят сборку Core и запускаются.</summary>
public class BuildInfoTests
{
    [Fact]
    public void Describe_MentionsCoreName()
    {
        Assert.Contains(BuildInfo.CoreName, BuildInfo.Describe());
    }
}
