using System.Collections.Generic;
using Game.Core.Rooms;
using Godot;

namespace Game.Arenas;

/// <summary>
/// Корень сцены комнаты (PLAN.md, шаг 14, «Правила комнат»): четыре гнезда дверей по серединам стен
/// (<see cref="RoomDoor"/>), точки входа по сторонам, точки появления врагов, своя навигационная сетка, свет и окружение.
/// Комнату ставит и меняет поток комнат (<c>Game.Run.RoomFlowController</c>); сама комната ничего не решает:
/// какие двери есть, говорит <see cref="Configure"/>, когда их открыть — <see cref="OpenExits"/>.
/// </summary>
/// <remarks>
/// <para>
/// Стороны — числа <see cref="DoorSide"/>: 1 — север (−Z), 2 — восток (+X), 3 — юг (+Z), 4 — запад (−X).
/// Комната своего <c>RoomDef</c> не знает: def ссылается на сцену, обратная ссылка дала бы цикл ресурсов.
/// </para>
/// <para>
/// Всё, что зовут сценарии GDScript, имеет типы Godot и своё имя без перегрузок (PLAN.md, «Правила смены комнаты»,
/// правило 5). Списки отдаются копией <see cref="Godot.Collections.Array"/>: поменять их снаружи нельзя.
/// </para>
/// <para>
/// Героя комната видит только телом на слое hero в зоне двери, классов героя не знает (фича arenas левее player).
/// </para>
/// </remarks>
public partial class Room : Node3D
{
    /// <summary>
    /// Герой вошёл в открытый выход <paramref name="side"/> (число <see cref="DoorSide"/>). Приходит из кадра физики
    /// двери, один раз на открытие: подписчик не меняет комнату в обработчике, а откладывает смену на свой кадр физики.
    /// </summary>
    [Signal] public delegate void ExitEnteredEventHandler(int side);

    [Export] private RoomDoor _doorNorth = null!;
    [Export] private RoomDoor _doorEast = null!;
    [Export] private RoomDoor _doorSouth = null!;
    [Export] private RoomDoor _doorWest = null!;

    /// <summary>Точка входа с севера: в 3 м от северной двери внутрь. Так же остальные три.</summary>
    [Export] private Node3D _entryNorth = null!;
    [Export] private Node3D _entryEast = null!;
    [Export] private Node3D _entrySouth = null!;
    [Export] private Node3D _entryWest = null!;

    /// <summary>Узел, чьи дочерние <see cref="Node3D"/> — точки появления врагов.</summary>
    [Export] private Node3D _spawnPoints = null!;

    private readonly List<int> _exits = new();

    /// <summary>Сторона входа (число <see cref="DoorSide"/>); 0 — <see cref="Configure"/> ещё не звали.</summary>
    public int Entry { get; private set; }

    /// <summary>Выходы открыты.</summary>
    public bool ExitsOpen { get; private set; }

    /// <summary>Стороны выходов (числа <see cref="DoorSide"/>) в порядке <see cref="Configure"/>. Копия.</summary>
    public Godot.Collections.Array<int> Exits => new(_exits);

    /// <summary>Узел точек появления: его дочерние узлы — сами точки. Его отдают заходу.</summary>
    public Node3D SpawnPoints => _spawnPoints;

    public override void _Ready()
    {
        // Подписка на свои дочерние двери: они живут столько же, сколько комната, отписка не нужна.
        // Лямбда помнит сторону (в C++ — [this, side]).
        for (int side = (int)DoorSide.North; side <= (int)DoorSide.West; side++)
        {
            int captured = side;
            DoorAt(side).HeroEntered += () => OnDoorEntered(captured);
        }
    }

    /// <summary>
    /// Ставит двери: вход <paramref name="entry"/> и выходы <paramref name="exits"/> — закрытые двери, остальные
    /// гнёзда — глухая стена. Выходы закрыты, пока не позовут <see cref="OpenExits"/>. Звать можно и до добавления
    /// в дерево, и после. Неверная сторона, повтор или выход на стороне входа — ошибка в журнал, такой выход пропускается;
    /// неверный вход — ошибка, двери не меняются.
    /// </summary>
    public void Configure(int entry, Godot.Collections.Array<int> exits)
    {
        if (!IsSide(entry))
        {
            GD.PushError($"{Name}: Configure — неверная сторона входа {entry}, двери не изменены.");
            return;
        }

        Entry = entry;
        ExitsOpen = false;
        _exits.Clear();
        foreach (int side in exits)
        {
            if (!IsSide(side) || side == entry || _exits.Contains(side))
            {
                GD.PushError($"{Name}: Configure — выход {side} неверен (вход {entry}, выходы {string.Join(",", exits)}), пропущен.");
                continue;
            }
            _exits.Add(side);
        }

        for (int side = (int)DoorSide.North; side <= (int)DoorSide.West; side++)
        {
            RoomDoor door = DoorAt(side);
            if (side == entry || _exits.Contains(side))
                door.Close();
            else
                door.MakeWall();
        }
    }

    /// <summary>Открывает все выходы. Вход остаётся закрытым: назад герой не возвращается.</summary>
    public void OpenExits()
    {
        ExitsOpen = true;
        foreach (int side in _exits)
            DoorAt(side).Open();
    }

    /// <summary>Закрывает все выходы.</summary>
    public void CloseExits()
    {
        ExitsOpen = false;
        foreach (int side in _exits)
            DoorAt(side).Close();
    }

    /// <summary>Гнездо двери на стороне <paramref name="side"/>; null — такой стороны нет.</summary>
    public RoomDoor? GetDoor(int side) => IsSide(side) ? DoorAt(side) : null;

    /// <summary>Точка входа на стороне <paramref name="side"/>; null — такой стороны нет.</summary>
    public Node3D? GetEntryPoint(int side) => side switch
    {
        (int)DoorSide.North => _entryNorth,
        (int)DoorSide.East => _entryEast,
        (int)DoorSide.South => _entrySouth,
        (int)DoorSide.West => _entryWest,
        _ => null,
    };

    /// <summary>Открытые выходы: узлы их дверей, по порядку <see cref="Exits"/>. Пусто, пока выходы закрыты. Копия.</summary>
    public Godot.Collections.Array<Node3D> GetOpenExits()
    {
        var result = new Godot.Collections.Array<Node3D>();
        foreach (int side in _exits)
        {
            RoomDoor door = DoorAt(side);
            if (door.IsOpen)
                result.Add(door);
        }
        return result;
    }

    /// <summary>Точки появления врагов (дочерние <see cref="Node3D"/> узла <see cref="SpawnPoints"/>). Копия.</summary>
    public Godot.Collections.Array<Node3D> GetSpawnPointList()
    {
        var result = new Godot.Collections.Array<Node3D>();
        foreach (Node child in _spawnPoints.GetChildren())
        {
            if (child is Node3D point)
                result.Add(point);
        }
        return result;
    }

    private void OnDoorEntered(int side)
    {
        // Вход открытым не бывает, но на всякий случай сообщаем только о выходах.
        if (ExitsOpen && _exits.Contains(side))
            EmitSignalExitEntered(side);
    }

    private static bool IsSide(int side) => side >= (int)DoorSide.North && side <= (int)DoorSide.West;

    private RoomDoor DoorAt(int side) => side switch
    {
        (int)DoorSide.North => _doorNorth,
        (int)DoorSide.East => _doorEast,
        (int)DoorSide.South => _doorSouth,
        _ => _doorWest,
    };
}
