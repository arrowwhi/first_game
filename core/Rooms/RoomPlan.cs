namespace Game.Core.Rooms;

/// <summary>
/// Текущая комната захода: какая она, с какой стороны вход и какие выходы (с заранее выбранными комнатами за ними).
/// Строит <see cref="RoomPlanner"/>.
/// </summary>
/// <param name="RoomId">Id комнаты (<see cref="RoomSpec.Id"/>).</param>
/// <param name="Kind">Вид комнаты.</param>
/// <param name="Entry">Сторона входа.</param>
/// <param name="Exits">Выходы по порядку сторон; от 1 до 3, стороны не повторяются и не совпадают со входом.</param>
// Сравнение записи по значению сравнивает список Exits по ссылке: две одинаковые по содержимому комнаты
// с разными списками не равны. Для проверок сравнивайте поля и элементы списка.
public sealed record RoomPlan(string RoomId, RoomKind Kind, DoorSide Entry, IReadOnlyList<RoomExit> Exits);
