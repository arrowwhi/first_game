namespace Game.Core;

/// <summary>Заглушка шага 0: доказывает, что слой Godot видит сборку Core. Удалить, когда в Core появится настоящий код.</summary>
public static class BuildInfo
{
    public const string CoreName = "Game.Core";

    public static string Describe() => $"{CoreName} подключена.";
}
