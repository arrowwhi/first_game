using Godot;
using Godot.Collections;

namespace Game.Shared;

/// <summary>
/// Один звук набора (<see cref="SoundBankDef"/>): событие игры и чем оно звучит. Вложенный подресурс набора без своего
/// файла; поле <see cref="Id"/> здесь — Id события из <see cref="SoundIds"/>, а не имя файла (CLAUDE.md, «Данные», правило 4).
/// Звук и музыка описываются одним классом: у музыки берётся первый файл и громкость, остальные поля не действуют.
/// </summary>
[GlobalClass]
public partial class SoundDef : Resource
{
    /// <summary>Id события: константа из <see cref="SoundIds"/> (<c>hit</c>, <c>ui_click</c>, <c>music_menu</c>).</summary>
    [Export] public StringName Id { get; set; } = new();

    /// <summary>Файлы звука. При каждом проигрывании берётся случайный: так частый звук не надоедает.</summary>
    [Export] public Array<AudioStream> Streams { get; set; } = new();

    /// <summary>Громкость, дБ: 0 — как в файле, −6 — вдвое тише по амплитуде.</summary>
    [Export] public float VolumeDb { get; set; }

    /// <summary>Разброс высоты тона, доля: 0,05 — случайно от 0,95 до 1,05 скорости. 0 — без разброса.</summary>
    [Export] public float PitchJitter { get; set; }

    /// <summary>Сколько таких звуков может звучать одновременно. Лишние запросы отбрасываются.</summary>
    [Export] public int MaxPolyphony { get; set; } = 4;

    /// <summary>Наименьший промежуток между двумя проигрываниями, с. Запрос раньше отбрасывается. 0 — без предела.</summary>
    [Export] public float MinInterval { get; set; }
}
