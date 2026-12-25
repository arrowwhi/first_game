using Game.Core.Rooms;
using Godot;

namespace Game.Arenas;

/// <summary>
/// Комната набора (PLAN.md, шаг 14): сцена комнаты, её вид, вес при случайном выборе и глубина, с которой она
/// появляется. Экземпляры лежат в data/rooms/, набор перечисляет их в <see cref="RoomPoolDef.Rooms"/>.
/// В Core уходит через <see cref="ToSpec"/> как <see cref="RoomSpec"/>. Во время игры только читается.
/// </summary>
/// <remarks>
/// Def ссылается на сцену, а сцена (корень <see cref="Room"/>) своего def не знает: обратная ссылка дала бы цикл
/// ресурсов «сцена → def → сцена», который Godot не загружает (как у врагов и волн, см. <c>WaveGroupDef</c>).
/// </remarks>
[GlobalClass]
public partial class RoomDef : Resource
{
    /// <summary>Имя файла .tres без расширения (room_stub). По нему планировщик Core называет комнату.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Сцена комнаты; её корень — <see cref="Room"/>. Проверяет поток комнат при подготовке захода.</summary>
    [Export] public PackedScene? Scene { get; set; }

    /// <summary>Вид комнаты. В .tres хранится число (<see cref="RoomKind"/>: 1 — боевая, 2 — босса).</summary>
    [Export] public RoomKind Kind { get; set; } = RoomKind.Combat;

    /// <summary>Вес при случайном выборе среди подходящих комнат; больше нуля.</summary>
    [Export] public float Weight { get; set; } = 1f;

    /// <summary>Глубина (номер комнаты с 1), с которой комната может появиться; не меньше 1.</summary>
    [Export] public int MinDepth { get; set; } = 1;

    /// <summary>Запись для Core. Числа не проверяет: набор целиком проверяет <see cref="RoomPoolDef.Validate"/>.</summary>
    public RoomSpec ToSpec() => new(Id, Kind, Weight, MinDepth);
}
