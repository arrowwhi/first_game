---
tags: [модель]
---

# EndlessRules

Правила бесконечного режима: какие враги в комнате на глубине N, какая там ступень сложности и уровень предметов, бюджет комнаты, где босс. Класс `Game.Core.Progression.EndlessRules`, файл `core/Progression/EndlessRules.cs`. Глубина — номер комнаты с 1. Замысел — `DESIGN.md` §3.1, порядок работ — PLAN.md, шаг 14; как правила работают вместе — [[Сложность по глубине]].

```csharp
public sealed class EndlessRules
{
    public const float MaxEnemyMultiplier = 1_000_000f;

    public EndlessRules(EndlessRulesSpec spec, DifficultyRules difficulty);

    public IReadOnlyList<string> Validate();
    public EncounterSpec EncounterAt(int depth, Random random);
    public TierSpec TierAt(int depth);
    public int TierNumberAt(int depth);
    public int ItemLevelAt(int depth);
    public int BudgetAt(int depth);
    public bool IsBossRoom(int depth);
}
```

- **Конструктор** проверяет только `null`. Плохие данные не бросают: их перечисляет `Validate`. Ошибки считаются один раз, потому что [[EndlessRulesSpec]] и [[DifficultyRules]] неизменяемые.
- **`Validate()`** — ошибки текстом по-русски, пустой список значит, что данные верны:
  - пустой список врагов или пустой элемент;
  - пустой или повторяющийся `EnemyId`, `Role` вне [[EndlessEnemyRole]], `Cost ≤ 0`, `MinDepth < 1`;
  - нет обычного врага с `MinDepth == 1`;
  - `FirstRoomBudget` меньше цены самого дешёвого обычного врага глубины 1;
  - `BudgetPerRoom < 0`, `MaxEnemiesPerRoom < 1`, `RoomsPerTier < 1`, `EliteFromDepth < 1`, `BossPeriod < 0`;
  - враг-босс при `BossPeriod == 0`; `BossPeriod > 0`, а врага-босса нет; `BossPeriod > 0`, а самый ранний босс открывается позже глубины `BossPeriod` (первая комната босса осталась бы пустой);
  - рост за последней ступенью (здоровья или урона) не конечен или меньше 1;
  - `GroupDelay` или `SpawnInterval` не конечны или меньше нуля;
  - множитель здоровья или урона у ступени [[DifficultyRules]] меньше, чем у предыдущей: иначе множители по глубине убывали бы;
  - веса числа выходов — тем же правилом, что у [[RoomPlanner]] (`RoomPlanner.ValidateExitCountWeights`).
- **Методы с глубиной**: при `depth < 1` бросают `ArgumentOutOfRangeException`, при непустом `Validate()` — `InvalidOperationException` с текстом ошибок.
- `EncounterAt(depth, random)` — состав комнаты, [[EncounterSpec]]:
  - открыты враги с `MinDepth <= depth`: обычные всегда, элита с `EliteFromDepth`, босс только в комнате босса;
  - обычная комната: пока врагов меньше `MaxEnemiesPerRoom` и остатка бюджета хватает хоть на одного открытого не-босса, берётся случайный из тех, кто по карману (равновероятно), и его цена вычитается; если не взят никто — самый дешёвый открытый обычный (при равной цене первый в списке), с верными данными этого не бывает;
  - комната босса: сначала один босс, равновероятно среди открытых; остальные набираются тем же правилом на остаток `max(0, BudgetAt(depth) − цена босса)`, босс входит в потолок `MaxEnemiesPerRoom`;
  - группы: по одной на `EnemyId` в порядке первого появления, босс первым; `StartDelay = номер группы × GroupDelay`, `SpawnInterval` из спецификации;
  - множители — из `TierAt(depth)`, `IsBoss` — `IsBossRoom(depth)`.
- `TierNumberAt(depth)` — `min(1 + (depth − 1) / RoomsPerTier, MaxTier)`.
- `TierAt(depth)` — новый [[TierSpec]]: множители здоровья и урона внутри ступени линейно от ступени к следующей, с первой комнаты последней ступени — множитель последней ступени × `рост^(depth − ((MaxTier − 1) × RoomsPerTier + 1))`, не больше `MaxEnemyMultiplier`. Веса редкости, множители опыта и золота — ступени `TierNumberAt(depth)` без сглаживания.
- `MaxEnemyMultiplier` — потолок множителей `TierAt` (миллион), чтобы геометрический рост на огромной глубине оставался конечным.
- `ItemLevelAt(depth)` — `DifficultyRules.ItemLevelForTier(TierNumberAt(depth))`.
- `BudgetAt(depth)` — `FirstRoomBudget + BudgetPerRoom × (depth − 1)`; на огромной глубине ограничен `int.MaxValue`.
- `IsBossRoom(depth)` — `BossPeriod > 0 && depth % BossPeriod == 0`.

## Решения

- **Остаток бюджета у босса.** Цена босса вычитается из бюджета его комнаты, остальные набираются на остаток `max(0, …)`, а босс входит в потолок врагов. Так комната босса не тяжелее соседних по сумме цен; дорогой босс на малой глубине приходит один.
- **Порядок групп** — по первому появлению врага в случайном наборе: босс всегда первый и выходит сразу (`StartDelay = 0`), порядок повторяется при одном зерне.
- **Рост с начала последней ступени**, а не после её конца: кривая множителей непрерывна, без полки длиной в ступень. При одной ступени рост идёт с первой комнаты.
- **Потолок множителя** `MaxEnemyMultiplier`: `TierSpec` не принимает бесконечность, а геометрический рост на глубине 100 000 туда уходит.

Рекорд режима хранит [[HeroProfile]]`.EndlessBest`.

## Тесты

`tests/Progression/EndlessRulesTests.cs`:
- каждая ошибка `Validate`, в том числе босс без врага-босса, поздний босс, убывающие ступени и неверные веса выходов (текст совпадает с `RoomPlanner.ValidateExitCountWeights`);
- исключения методов при неверных данных и при глубине меньше 1;
- `TierNumberAt`, `ItemLevelAt`, точные множители `TierAt` внутри ступени и с начала последней, одна ступень, рост 1, потолок на глубине 100 000 и `int.MaxValue`, веса редкости, опыт и золото без сглаживания;
- монотонность на глубинах 1–1000 (одна ступень, пять, равные соседние; разная длина ступени и рост): множители, бюджет и номер ступени не убывают, на первой комнате ступени множитель равен множителю ступени;
- состав на 300 глубинах и пяти зёрнах: цена не больше бюджета (у босса — остатка), жадный набор, потолок врагов, `MinDepth`, элита не раньше срока, ровно один босс в комнатах босса и ни одного в остальных, задержки групп; повторяемость при одном зерне; равновероятный выбор; несколько боссов;
- `BudgetAt`, `IsBossRoom` с периодом 0 и 10.
