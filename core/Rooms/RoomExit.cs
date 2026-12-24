namespace Game.Core.Rooms;

/// <summary>
/// Выход из комнаты и заранее выбранная комната за ним (PLAN.md, шаг 14). <see cref="Kind"/> — чтобы позже
/// показать над дверью, какая комната за ней.
/// </summary>
/// <param name="Side">Сторона выхода: север, восток или запад.</param>
/// <param name="RoomId">Id комнаты за выходом (<see cref="RoomSpec.Id"/>).</param>
/// <param name="Kind">Вид комнаты за выходом.</param>
public sealed record RoomExit(DoorSide Side, string RoomId, RoomKind Kind);
