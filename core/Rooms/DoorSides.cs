namespace Game.Core.Rooms;

/// <summary>Вопросы к <see cref="DoorSide"/>.</summary>
public static class DoorSides
{
    // Своя копия за обёрткой только для чтения: привести её обратно к массиву и поменять нельзя.
    private static readonly IReadOnlyList<DoorSide> Exits = Array.AsReadOnly([DoorSide.North, DoorSide.East, DoorSide.West]);

    /// <summary>
    /// Стороны, на которых бывают выходы: север, восток, запад. Юг — всегда вход: назад герой не возвращается.
    /// </summary>
    public static IReadOnlyList<DoorSide> ExitSides => Exits;

    /// <summary>
    /// Противоположная сторона: север ↔ юг, восток ↔ запад. Вход следующей комнаты — напротив выхода, через который
    /// герой ушёл из текущей.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Число вне перечисления.</exception>
    // this в первом параметре — метод расширения: вызывается как side.Opposite(), хотя живёт в другом классе.
    // В C++ так не бывает, ближе всего свободная функция opposite(side).
    public static DoorSide Opposite(this DoorSide side) => side switch
    {
        DoorSide.North => DoorSide.South,
        DoorSide.South => DoorSide.North,
        DoorSide.East => DoorSide.West,
        DoorSide.West => DoorSide.East,
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Неизвестная сторона двери."),
    };
}
