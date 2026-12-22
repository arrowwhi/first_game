---
tags: [модель]
---

# LootRoller

Бросок добычи по таблице и выбор базы для выпавшего предмета. Статический класс `Game.Core.Items.LootRoller`, файл `core/Items/LootRoller.cs`. Шаг 9. Как работает: [[Добыча с монстров]].

```csharp
public static class LootRoller
{
    public static LootDrop Roll(LootTableSpec table, Random rng);
    public static ItemBaseSpec PickBase(IReadOnlyList<ItemBaseSpec> bases, Random rng);
}
```

## Roll

Броски идут в фиксированном порядке, поэтому одно зерно и одна таблица дают один результат:

1. золото: равномерно из `[GoldMin, GoldMax]` включительно (`NextInt64`, без переполнения при `int.MaxValue`);
2. зелье здоровья;
3. зелье маны;
4. шанс усиления, и если выпало — какое, по весам `BuffWeights`;
5. шанс предмета, и если выпал — редкость через `ItemGenerator.RollRarity` ([[ItemGenerator]]).

Шанс проверяется как `NextDouble() < шанс`: 0 не выпадает никогда, 1 — всегда. Бросок шанса делается всегда, даже при 0 и 1. Выбор усиления — тот же приём, что у редкости: точка на отрезке длиной в сумму весов, обход по возрастанию числа перечисления, а не в порядке словаря.

Результат — [[LootDrop]]. Уровня предмета `Roll` не знает и предмета не строит.

## PickBase

Равновероятный выбор базы из списка (`rng.Next(count)`). Пустой список — `ArgumentException`, `null` в списке или вместо `rng` — `ArgumentNullException`. Список баз даёт [[ItemDatabaseDef]] (`BaseSpecs()`).

## Тесты

`tests/Items/LootRollerTests.cs`, фиксированные зёрна: одно зерно — одинаковые 200 бросков, разные зёрна — разные; шансы 0 и 1; оба края диапазона золота; доли зелий, усиления и предмета на 20 000 бросков; веса усилений и редкостей; редкость совпадает с `RollRarity` на том же потоке; равные доли баз в `PickBase`; отказы.
