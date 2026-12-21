using Godot;

namespace Game.Run;

/// <summary>
/// Одна группа одинаковых врагов внутри волны: какая сцена, сколько, когда и с каким шагом появляются.
/// Вложенный подресурс файла волны (wave_01.tres): своего файла и своего Id у группы нет.
/// </summary>
/// <remarks>
/// Волна ссылается на сцену врага, а не на EnemyDef. Врага в игре создаёт сцена: модель, узлы
/// и свой EnemyDef в поле _def корня. Сам EnemyDef сцены не знает, а добавить в него ссылку на сцену нельзя:
/// получился бы цикл ресурсов «сцена → def → сцена», который Godot не загружает.
/// </remarks>
[GlobalClass] // в редакторе: у волны в списке Groups → «Новый WaveGroupDef»
public partial class WaveGroupDef : Resource
{
    /// <summary>
    /// Сцена врага. Её корень — Game.Enemies.Enemy,
    /// например res://features/enemies/skeleton_minion/skeleton_minion.tscn.
    /// </summary>
    // PackedScene? — ссылка может быть пустой (в C++ — указатель, который может быть nullptr).
    [Export] public PackedScene? EnemyScene { get; set; }

    /// <summary>Сколько врагов в группе.</summary>
    [Export] public int Count { get; set; } = 1;

    /// <summary>Задержка от начала волны до появления первого врага группы, с.</summary>
    [Export] public float StartDelay { get; set; } = 0f;

    /// <summary>Пауза между появлениями врагов этой группы, с.</summary>
    [Export] public float SpawnInterval { get; set; } = 0.5f;
}
