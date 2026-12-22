using Godot;
using Godot.Collections;

namespace Game.Shared;

/// <summary>
/// Набор звуков игры: какие файлы звучат на какие события (<see cref="SoundIds"/>), с какой громкостью и пределами.
/// Экземпляр — <c>data/audio/sound_bank.tres</c>, его читает автозагрузка <c>Sound</c>. Заменить звук — подменить
/// файл в <see cref="SoundDef.Streams"/>, код при этом не меняется.
/// </summary>
[GlobalClass]
public partial class SoundBankDef : Resource
{
    /// <summary>Id набора, равен имени файла без расширения (<c>sound_bank</c>).</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Звуки событий: удары, подбор, интерфейс. Id в списке не повторяются.</summary>
    [Export] public Array<SoundDef> Sounds { get; set; } = new();

    /// <summary>Фоновая музыка: меню и лагерь, бой, босс. Файлы зациклены в своих <c>.import</c>.</summary>
    [Export] public Array<SoundDef> Music { get; set; } = new();
}
