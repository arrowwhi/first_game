using Godot;
using Godot.Collections;

namespace Game.Run;

/// <summary>
/// Одна волна: группы врагов, которые идут одновременно, каждая со своей задержкой.
/// Волна заканчивается, когда убиты все её враги; таймера нет (DESIGN.md, раздел 3).
/// Экземпляры лежат в data/levels/&lt;уровень&gt;/, уровень перечисляет их в LevelDef.Waves.
/// Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class WaveDef : Resource
{
    /// <summary>Имя файла .tres без расширения (wave_01). Уникально в пределах уровня.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Группы врагов. Пустые ячейки списка пропускаются.</summary>
    // Array<T> — массив движка с типом элементов, его понимают редактор и формат .tres.
    // Обычный List<T> из C# экспортировать нельзя: движок не знает, как его хранить.
    [Export] public Array<WaveGroupDef> Groups { get; set; } = new();

    /// <summary>Сколько всего врагов в волне: сумма Count по группам, пустые ячейки не считаются.</summary>
    public int TotalEnemies()
    {
        int total = 0;
        foreach (WaveGroupDef? group in Groups)
        {
            if (group != null)
                total += group.Count;
        }
        return total;
    }
}
