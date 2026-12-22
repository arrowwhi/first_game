---
tags: [модель]
---

# LootTableSpec

Таблица добычи одного вида монстра: золото, шансы зелий, усиления и предмета, веса усилений и редкостей. Класс `Game.Core.Items.LootTableSpec`, файл `core/Items/LootTableSpec.cs`. Шаг 9. Приходит из ресурса [[LootTableDef]] через `ToSpec()`, бросает её [[LootRoller]].

```csharp
public sealed class LootTableSpec
{
    public LootTableSpec(int goldMin, int goldMax,
        float healthPotionChance, float manaPotionChance,
        float buffChance, IReadOnlyDictionary<BuffKind, float> buffWeights,
        float itemChance, IReadOnlyDictionary<Rarity, float> itemRarityWeights);
    public LootTableSpec(/* те же восемь */, float namedChance);   // шаг 11

    public int GoldMin { get; }
    public int GoldMax { get; }            // включительно
    public float HealthPotionChance { get; }
    public float ManaPotionChance { get; }
    public float BuffChance { get; }
    public IReadOnlyDictionary<BuffKind, float> BuffWeights { get; }
    public float ItemChance { get; }
    public IReadOnlyDictionary<Rarity, float> ItemRarityWeights { get; }
    public float NamedChance { get; }      // шанс именного предмета, по умолчанию 0
}
```

Класс, а не `record`, как [[TierSpec]]: внутри словари, а `record` сравнивал бы их по ссылке. Словари копируются и наружу отдаются только для чтения.

## Проверки

Конструктор бросает исключение с именем параметра, если:

- `goldMin` меньше нуля (`ArgumentOutOfRangeException`) или больше `goldMax` (`ArgumentException`);
- шанс вне `[0, 1]` или `NaN` (`ArgumentOutOfRangeException`);
- ключ веса вне перечисления, вес отрицательный, `NaN` или бесконечность (`ArgumentOutOfRangeException`);
- шанс усиления или предмета больше нуля, а все соответствующие веса нулевые (`ArgumentException`): выпасть было бы нечему;
- словарь весов равен `null` (`ArgumentNullException`).

Требования к весам редкостей те же, что у `ItemGenerator.RollRarity` ([[ItemGenerator]]), только проверяются сразу при создании. При шансе 0 веса могут быть пустыми или нулевыми: бросок до них не дойдёт.

## Чего здесь нет

- **Уровня предмета.** Он равен ступени сложности и приходит от вызывающего ([[Ступени сложности]]).
- **Длительности усиления.** Её задаёт тот, кто применяет усиление.

## Шанс именного

`NamedChance` в `[0, 1]`, проверяется как остальные шансы. Конструктор с восемью параметрами делегирует новому с `namedChance = 0`, поэтому старые вызовы не изменились. Именной не зависит от шанса обычного предмета: при `NamedChance = 1` он выпадает даже при `ItemChance = 0`. Как работает: [[Именные предметы]].

## Тесты

`tests/Items/LootTableSpecTests.cs`: значения и копии словарей, все отказы конструктора, `NamedChance` по умолчанию и вне диапазона.
