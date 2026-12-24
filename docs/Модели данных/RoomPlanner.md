---
tags: [модель]
---

# RoomPlanner

Выбор комнат цепочки: первая комната, затем следующая через выход, который выбрал герой. Класс `Game.Core.Rooms.RoomPlanner`, файл `core/Rooms/RoomPlanner.cs`. Правила — PLAN.md, шаг 14, «Правила комнат».

```csharp
public sealed class RoomPlanner
{
    public RoomPlanner(IReadOnlyList<RoomSpec> pool, IReadOnlyList<float> exitCountWeights, Random random);

    public static IReadOnlyList<string> Validate(IReadOnlyList<RoomSpec> pool, IReadOnlyList<float> exitCountWeights);
    public static IReadOnlyList<string> ValidateExitCountWeights(IReadOnlyList<float> exitCountWeights);

    public RoomPlan First(RoomKind nextKind = RoomKind.Combat);
    public RoomPlan Next(RoomPlan current, DoorSide exitSide, int depth, RoomKind kind,
        RoomKind nextKind = RoomKind.Combat);
}
```

- **Конструктор** копирует набор ([[RoomSpec]]) и веса числа выходов: элемент `i` — вес числа выходов `i + 1`. `null` — `ArgumentNullException`. Ошибки данных — `ArgumentException` с их текстом. Сначала проверяется набор (`ParamName = "pool"`), затем веса (`"exitCountWeights"`); исключение называет первую группу с ошибками. `Random` — генератор захода с зерном.
- **`Validate`** — ошибки текстом по-русски, пустой список значит, что данные верны: пустой набор, пустой элемент, пустой или повторяющийся Id, вид вне [[RoomKind]], вес не конечный или ≤ 0, `MinDepth < 1`, нет боевой комнаты с `MinDepth == 1`, а также ошибки весов.
- **`ValidateExitCountWeights`** — общее правило весов: ровно три, каждый конечный и ≥ 0, не все нулевые. Тем же правилом веса в данных режима проверяет [[EndlessRules]]`.Validate` ([[EndlessRulesSpec]]`.ExitCountWeights`).
- **`First(nextKind)`** — первая комната: глубина 1, вид `Combat`, вход с юга. `nextKind` — вид комнат, которые заранее выбираются за её выходами, то есть комнат глубины 2 ([[RoomExit]]`.Kind`).
- **`Next(current, exitSide, depth, kind, nextKind)`** — следующая комната через выход `exitSide` текущей:
  - `depth` — глубина новой комнаты, не меньше 2 (иначе `ArgumentOutOfRangeException`);
  - `kind` — нужный вид новой комнаты; если такого вида в наборе нет, берётся `Combat`;
  - `nextKind` — вид комнат, которые заранее выбираются за её выходами (глубина `depth + 1`);
  - `exitSide` не среди `current.Exits` — `ArgumentException`;
  - вход новой — `exitSide.Opposite()` ([[DoorSide]]);
  - комната — та, что заранее выбрана за этим выходом, если она подходит по виду и `MinDepth`, иначе выбирается заново.

  Вид комнаты по глубине (например, босс в каждой 10-й) решает вызывающий через [[EndlessRules]]`.IsBossRoom`.

> [!warning] Тела — заглушка до 14.A2
> У каждой комнаты ровно один выход, на север, поэтому вход пока всегда с юга. Комната — первая подходящая из набора по виду и глубине, иначе первая боевая. Случайность не используется, хотя `Random` хранится. Веса комнат и выходов, «без повтора подряд», число и стороны выходов — в 14.A2.

Связанные: [[RoomPlan]], [[RoomSpec]], [[RoomExit]].

## Тесты

`tests/Rooms/RoomPlannerTests.cs`: каждая ошибка `Validate`; общее правило весов; `ParamName` исключения конструктора (набор, только веса, оба сразу); копия набора; `First` — вход с юга, один выход на север, вид `Combat`; `Next` — вход с юга, заранее выбранная комната и её замена, нужного вида нет → `Combat`, неверная сторона и глубина меньше 2 → исключение.
