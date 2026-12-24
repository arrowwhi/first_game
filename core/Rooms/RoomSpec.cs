namespace Game.Core.Rooms;

/// <summary>
/// Запись комнаты из набора (<c>RoomDef.ToSpec()</c>): Id, вид, вес при случайном выборе и глубина, с которой
/// комната может появиться. Сцену комнаты Core не знает: слой Godot находит её по <see cref="Id"/>.
/// Конструктор ничего не проверяет: проверка всего набора — <see cref="RoomPlanner.Validate"/>.
/// </summary>
/// <param name="Id">Id комнаты, равный имени файла <c>.tres</c>.</param>
/// <param name="Kind">Вид комнаты.</param>
/// <param name="Weight">Вес при случайном выборе; конечный, больше нуля.</param>
/// <param name="MinDepth">Глубина, с которой комната может появиться; не меньше 1.</param>
// Позиционная запись: свойства, конструктор и сравнение по значению компилятор пишет сам.
public sealed record RoomSpec(string Id, RoomKind Kind, float Weight, int MinDepth);
