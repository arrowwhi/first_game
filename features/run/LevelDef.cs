using Godot;
using Godot.Collections;

namespace Game.Run;

/// <summary>
/// Уровень: волны подряд, по DESIGN.md их десять. Экземпляры лежат в data/levels/&lt;уровень&gt;/.
/// Победа в заходе — пройдена последняя волна списка. Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class LevelDef : Resource
{
    /// <summary>Имя файла .tres без расширения (level_01). После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Волны по порядку. Явный список, а не сканирование папки: порядок и состав видны в одном файле.</summary>
    [Export] public Array<WaveDef> Waves { get; set; } = new();

    /// <summary>
    /// За сколько секунд до появления врага подсвечивается место (DESIGN.md, раздел 7), с.
    /// Пока не используется: временный RunController создаёт врагов сразу, подсветку сделает менеджер волн.
    /// </summary>
    [Export] public float SpawnWarningTime { get; set; } = 1f;
}
