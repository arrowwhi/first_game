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
}
```

| Метод | Что делает |
|---|---|
| `Generate` | собирает [[ItemInstance]]: бонусы из набора слота ([[AffixSpec]]) по числу, которое даёт [[Rarity]] |
| `RollRarity` | бросает редкость по весам |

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

`Min > Max` у бонуса ловит уже конструктор [[AffixSpec]]: такую запись нельзя создать.
