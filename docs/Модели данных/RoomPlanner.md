---
tags: [модель]
---

# RoomPlanner

Выбор комнат цепочки: первая комната, затем следующая через выход, который выбрал герой. Класс `Game.Core.Rooms.RoomPlanner`, файл `core/Rooms/RoomPlanner.cs`. Правила — PLAN.md, шаг 14, «Правила комнат»; как они работают вместе — [[Планировщик комнат]].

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
- **Выбор комнаты** для глубины `d` и вида `k`: кандидаты — комнаты вида `k` с `MinDepth <= d`; вида нет в наборе или он ещё не открыт — `Combat`; комната, бывшая прямо перед этой, исключается, если кандидатов больше одного; выбор по `Weight` из генератора.
- **Выходы**: число 1–3 по весам, обрезанное числом свободных сторон (`DoorSides.ExitSides` без входа); стороны случайные среди свободных; порядок `Exits` — север, восток, запад. За каждым выходом заранее выбрана комната глубины `d + 1` вида `nextKind` по тем же правилам, без повтора текущей; разные выходы могут вести в одну комнату. `RoomExit.Kind` — вид выбранной комнаты, после отката к `Combat`.
- **`First(nextKind)`** — первая комната: глубина 1, вид `Combat`, вход с юга, предыдущей комнаты нет. `nextKind` — вид комнат, которые заранее выбираются за её выходами, то есть комнат глубины 2 ([[RoomExit]]`.Kind`).
- **`Next(current, exitSide, depth, kind, nextKind)`** — следующая комната через выход `exitSide` текущей:
  - `depth` — глубина новой комнаты, не меньше 2 (иначе `ArgumentOutOfRangeException`);
  - `kind` — нужный вид новой комнаты; если такого вида в наборе нет или он ещё не открыт на этой глубине, берётся `Combat`;
  - `nextKind` — вид комнат, которые заранее выбираются за её выходами (глубина `depth + 1`);
  - `exitSide` не среди `current.Exits` — `ArgumentException`;
  - вход новой — `exitSide.Opposite()` ([[DoorSide]]);
  - комната — та, что заранее выбрана за этим выходом, если она подходит: нужного вида (после отката), открыта на этой глубине и не повторяет `current.RoomId`, когда есть из чего выбрать. Иначе выбирается заново без повтора `current.RoomId`.

  Вид комнаты по глубине (например, босс в каждой 10-й) решает вызывающий через [[EndlessRules]]`.IsBossRoom`.

Вся случайность — из переданного `Random`: одно зерно и одни и те же выходы дают ту же цепочку.

Связанные: [[RoomPlan]], [[RoomSpec]], [[RoomExit]].

## Тесты

`tests/Rooms/RoomPlannerTests.cs`: каждая ошибка `Validate`; общее правило весов; `ParamName` исключения конструктора (набор, только веса, оба сразу); копия набора; `First` — вход с юга, порядок выходов, вид за выходами; `Next` — вход напротив выхода, обрезка числа выходов при входе сбоку, заранее выбранная комната и её замена (закрыта, повторяет текущую, другого вида), откат вида к `Combat` (вида нет, вид не открыт), неверная сторона и глубина меньше 2 → исключение; цепочки — одно зерно, 10 000 шагов случайного прохода, одна комната в наборе; доли весов комнат, числа выходов и сторон, вес 0.
