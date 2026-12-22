---
tags: [модель]
---

# ItemGenerator

Случайные предметы. Статический класс `Game.Core.Items.ItemGenerator`, файл `core/Items/ItemGenerator.cs`.

```csharp
public static class ItemGenerator
{
    public static ItemInstance Generate(
        ItemBaseSpec itemBase, int level, Rarity rarity, IReadOnlyList<AffixSpec> affixPool, Random rng);

    public static Rarity RollRarity(IReadOnlyDictionary<Rarity, float> weights, Random rng);
    public static Rarity RollRarityWithFloor(IReadOnlyDictionary<Rarity, float> tableWeights,
        IReadOnlyDictionary<Rarity, float> floorWeights, Random rng);
    public static Rarity RaiseToFloor(Rarity rolled, IReadOnlyDictionary<Rarity, float> floorWeights, Random rng);
}
```

| Метод | Что делает |
|---|---|
| `Generate` | собирает [[ItemInstance]]: бонусы из набора слота ([[AffixSpec]]) по числу, которое даёт [[Rarity]] |
| `RollRarity` | бросает редкость по весам |
| `RollRarityWithFloor` | «лучшая из двух» (шаг 11): бросок по весам таблицы, затем `RaiseToFloor` с весами пола |
| `RaiseToFloor` | `max(выпавшая, бросок по весам пола)`; если выше выпавшей у пола нет редкости с весом больше нуля, бросок не делается и генератор не тратится |

Пол — веса ступени сложности ([[TierSpec]]`.LootRarityWeights`). `P(итог ≤ r) = Fтаблицы(r) × Fпола(r)`. Пол «только обычный» не меняет ни результата, ни расхода генератора. Правило, доли и почему так: [[Ступень в добыче]]. Проверку весов `RollRarity` делит с бросками пола внутренний метод `CheckWeights` (`internal`, виден только внутри `Game.Core`).

Как именно выбираются бонусы и значения: [[Генерация предметов]].

Случайность только через переданный `System.Random`: при одном зерне и одних данных результат один и тот же. Встроенных наборов бонусов и весов редкостей нет, всё приходит как данные.

## Отказы

Неверный ввод — исключение с именем параметра:

| Ввод | Исключение | Параметр |
|---|---|---|
| уровень меньше 1 | `ArgumentOutOfRangeException` | `level` |
| редкость вне перечисления | `ArgumentOutOfRangeException` | `rarity` |
| бонус с одним Id дважды в наборе | `ArgumentException` | `affixPool` |
| пустой элемент набора | `ArgumentNullException` | `affixPool` |
| вес отрицательный, `NaN`, бесконечность или редкость вне перечисления | `ArgumentOutOfRangeException` | `weights` |
| все веса нулевые или весов нет | `ArgumentException` | `weights` |
| то же у весов таблицы или пола в `RollRarityWithFloor`, `RaiseToFloor` (пол проверяется всегда, даже без броска) | как выше | `tableWeights`, `floorWeights` |
| выпавшая редкость вне перечисления в `RaiseToFloor` | `ArgumentOutOfRangeException` | `rolled` |

`Min > Max` у бонуса ловит уже конструктор [[AffixSpec]]: такую запись нельзя создать.
