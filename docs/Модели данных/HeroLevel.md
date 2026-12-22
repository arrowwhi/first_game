---
tags: [модель]
---

# HeroLevel

Постоянный уровень героя: опыт, уровень, свободные и разложенные очки основных характеристик. Класс `Game.Core.Progression.HeroLevel`, файл `core/Progression/HeroLevel.cs`.

```csharp
public sealed class HeroLevel
{
    public HeroLevel(LevelRules rules);
    public static HeroLevel FromState(LevelRules rules, int level, int experience,
        int unspentPoints, IReadOnlyDictionary<StatId, int> allocated);

    public LevelRules Rules { get; }
    public int Level { get; }
    public int Experience { get; }
    public int ExperienceToNext { get; }
    public int UnspentPoints { get; }
    public IReadOnlyDictionary<StatId, int> Allocated { get; }

    public int AddExperience(int amount);
    public int AllocatedTo(StatId primary);
    public bool TryAllocate(StatId primary, int points);
    public int ResetAllocation();
    public void ApplyTo(StatBlock stats);
    public void ApplyTo(StatBlock stats, Func<StatId, float> startingPrimary);

    public event Action<int>? LeveledUp;
    public event Action? ExperienceChanged;
    public event Action? PointsChanged;
}
```

| Член | Смысл |
|---|---|
| `Level` | уровень, с 1 |
| `Experience` | опыт **внутри текущего уровня**: от 0 до `ExperienceToNext`, не включая |
| `ExperienceToNext` | `Rules.CostToNext(Level)` |
| `UnspentPoints` | свободные очки |
| `Allocated` | разложенные очки по четырём основным; обёртка только для чтения |
| `AddExperience(n)` | начислить опыт; возвращает, сколько уровней получено (0 — уровень не изменился), см. [[Уровень героя и очки характеристик]] |
| `TryAllocate(p, n)` | разложить `n` очков в основную `p`; `false`, если свободных меньше |
| `ResetAllocation()` | вернуть все разложенные очки в свободные; возвращает их число |
| `ApplyTo(stats)` | записать базы основных в [[StatBlock]] |
| `ApplyTo(stats, startingPrimary)` | то же, но стартовую базу основной даёт функция (шаг 13: база класса, `HeroProfile.StartingPrimary`) |

`AddExperience` возвращала `void` до экрана характеристик; замена на `int` совместима по исходникам: вызов, который результат не читает, компилируется как прежде. Сколько очков пришло, вызывающий получает как `уровни × Rules.PointsPerLevel`.

## Ошибки и отказы

- Отказ — только у `TryAllocate`: свободных очков меньше `n`. Возвращает `false`, ничего не меняется, событий нет.
- Исключения — на ошибки вызова: отрицательный опыт, `n < 1`, производная характеристика вместо основной (`ArgumentException` с `ParamName == "primary"`), `null`.

## События

Обычные `event Action<...>` сборки логики, после того как изменение применено целиком.

- `ExperienceChanged` — при каждом начислении больше нуля.
- `LeveledUp(новый уровень)` — один раз на начисление, даже если уровней несколько.
- `PointsChanged` — изменились свободные или разложенные очки (уровень с ненулевыми очками за уровень, раскладка, сброс).

Порядок при начислении: `ExperienceChanged`, `LeveledUp`, `PointsChanged`.

## Связь с характеристиками

`ApplyTo(stats)` одной пакетной правкой (`StatBlock.Batch`) вызывает `SetBase` для четырёх основных: `база = LevelRules.StartingPrimary(p) + разложенные очки`. Повторный вызов ничего не меняет: `SetBase` перезаписывает базу. Модификаторы предметов и способностей висят отдельно и не трогаются. Перегрузка `ApplyTo(stats, startingPrimary)` берёт стартовую базу не из `LevelRules`, а из переданной функции (`Func<StatId, float>` — как `std::function<float(StatId)>`): так [[HeroProfile]] ставит базу своего класса ([[Классы героя]]); `ApplyTo(stats)` — это она же с `Rules.StartingPrimary`. Подписки на события сам `HeroLevel` не делает: её держит [[HeroProfile]], он вызывает `ApplyTo` при создании, после каждого `PointsChanged` и при смене класса. Ту же перегрузку с базой класса зовёт предпросмотр раскладки в [[AllocationDraft]].

## Восстановление

`FromState(...)` собирает объект из простых значений сохранения. Проверяется: уровень ≥ 1, опыт ≥ 0, очки ≥ 0, ключи `allocated` — основные. Сумма очков с уровнем **не** сверяется: при смене `PointsPerLevel` старое сохранение должно открываться.

> [!warning] Черновик: старое сохранение после смены баланса
> Если стоимость уровня в новых [[LevelRules]] стала меньше и сохранённого опыта хватает на следующий уровень, это не ошибка. Опыт проходит через ту же петлю повышения, что и `AddExperience`: уровень растёт, стоимость вычитается, за каждый новый уровень прибавляется `PointsPerLevel` свободных очков. Событий нет: объект ещё никому не отдан.

> [!warning] Черновик
> `ResetAllocation` в `DESIGN.md` не описан: будет ли сброс в игре и сколько он стоит, не решено. В коде он есть, потому что тривиален.

## Тесты

`tests/Progression/HeroLevelTests.cs`: многоуровневое начисление и число полученных уровней, отказ в раскладке сверх очков и в производную, идемпотентное `ApplyTo`, пересчёт здоровья от Выносливости, восстановление, в том числе с опытом больше стоимости уровня.
