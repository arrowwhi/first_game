---
tags: [модель]
---

# LevelRules

Числа уровней героя: стоимость уровней, очки за уровень, стартовые основные характеристики. Класс `Game.Core.Progression.LevelRules`, файл `core/Progression/LevelRules.cs`. С шага 13 стартовую базу героя в игре даёт класс ([[HeroClassSpec]] `BasePrimaries`); `StartingPrimary` отсюда — запасная база для класса без своей и для правил без классов.

```csharp
public sealed class LevelRules
{
    public LevelRules(int baseCost, int costPerLevel, int pointsPerLevel,
        IReadOnlyDictionary<StatId, float>? startingPrimaries = null);

    public int BaseCost { get; }
    public int CostPerLevel { get; }
    public int PointsPerLevel { get; }

    public int CostToNext(int level);
    public float StartingPrimary(StatId primary);
}
```

| Член | Смысл |
|---|---|
| `BaseCost` | опыт для перехода 1 → 2, больше нуля |
| `CostPerLevel` | на сколько дорожает каждый следующий уровень, не меньше нуля |
| `PointsPerLevel` | свободных очков за уровень, не меньше нуля (DESIGN.md: черновик 3) |
| `CostToNext(L)` | `BaseCost + CostPerLevel × (L − 1)`; `L < 1` — `ArgumentOutOfRangeException`, переполнение `int` — `OverflowException` |
| `StartingPrimary(p)` | стартовая база основной до раскладки очков; не указанная — 0; производная — `ArgumentException` |

Ключи `startingPrimaries` — только основные характеристики, значения конечные. Словарь копируется.

Это класс, а не `record`, как [[StatRules]]: внутри словарь, а сравнение `record` по значению сравнило бы его по ссылке.

> [!warning] Черновик
> Формула стоимости линейная: `BaseCost + CostPerLevel × (L − 1)`. В `DESIGN.md` сказано только «стоимость растёт», вид роста и числа не выбраны (раздел 11). Предельного уровня нет. Встроенных чисел (`Default`) нет: их передаёт вызывающий.

Откуда числа: [[LevelRulesDef]] (`data/progression/level_rules.tres`). Кто пользуется: [[HeroLevel]]. Как работает: [[Уровень героя и очки характеристик]].

## Тесты

`tests/Progression/LevelRulesTests.cs`.
