using System.Collections.Generic;
using Game.Core.Rooms;
using Godot;

namespace Game.Arenas;

/// <summary>
/// Набор комнат уровня (PLAN.md, шаг 14): явный список <see cref="RoomDef"/>, а не сканирование папки
/// (CLAUDE.md, «Данные», правило 5). Экземпляры лежат в data/rooms/, уровень ссылается на набор полем
/// <c>LevelDef.Rooms</c>. Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class RoomPoolDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Комнаты набора. Пустых элементов быть не должно: их называет <see cref="Validate"/>.</summary>
    [Export] public Godot.Collections.Array<RoomDef> Rooms { get; set; } = new();

    /// <summary>Записи для Core по порядку списка; пустые элементы пропускаются (о них сообщает <see cref="Validate"/>).</summary>
    public IReadOnlyList<RoomSpec> ToSpecs()
    {
        var specs = new List<RoomSpec>(Rooms.Count);
        foreach (RoomDef? room in Rooms)
        {
            if (room != null)
                specs.Add(room.ToSpec());
        }
        return specs;
    }

    /// <summary>Комната набора с Id <paramref name="id"/>; null — такой нет.</summary>
    public RoomDef? FindRoom(string id)
    {
        foreach (RoomDef? room in Rooms)
        {
            if (room != null && room.Id == id)
                return room;
        }
        return null;
    }

    /// <summary>
    /// Ошибки набора текстом, по одной на элемент; пусто — набор верен. Проверяет пустые элементы, сцены (задана,
    /// корень — <see cref="Room"/>) и правила планировщика Core (<see cref="RoomPlanner.Validate"/>: Id, вид, вес,
    /// глубина, боевая комната с глубины 1) вместе с весами числа выходов <paramref name="exitCountWeights"/>
    /// (у бесконечного режима они лежат в <c>EndlessRulesDef.ExitCountWeights</c>).
    /// </summary>
    public Godot.Collections.Array<string> Validate(Godot.Collections.Array<float> exitCountWeights)
    {
        var errors = new Godot.Collections.Array<string>();
        for (int i = 0; i < Rooms.Count; i++)
        {
            RoomDef? room = Rooms[i];
            if (room == null)
            {
                errors.Add($"{Id}: комната {i} не задана");
                continue;
            }

            if (room.Scene == null)
            {
                errors.Add($"{Id}: у комнаты {room.Id} не задана сцена (Scene)");
                continue;
            }

            // Корень проверяется копией: создать, посмотреть тип, сразу удалить (Free — узел ни разу не был в дереве).
            Node root = room.Scene.Instantiate();
            if (root is not Room)
                errors.Add($"{Id}: корень сцены {room.Scene.ResourcePath} комнаты {room.Id} не Room");
            root.Free();
        }

        var weights = new List<float>(exitCountWeights);
        foreach (string error in RoomPlanner.Validate(ToSpecs(), weights))
            errors.Add($"{Id}: {error}");
        return errors;
    }
}
