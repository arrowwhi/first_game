---
tags: [модель]
---

# LootDrop

Что выпало из одного монстра. Запись `Game.Core.Items.LootDrop`, файл `core/Items/LootDrop.cs`. Шаг 9. Результат `LootRoller.Roll` ([[LootRoller]]).

```csharp
public sealed record LootDrop
{
    public LootDrop(int gold, bool healthPotion, bool manaPotion, BuffKind? buff, Rarity? itemRarity);

    public int Gold { get; }
    public bool HealthPotion { get; }
    public bool ManaPotion { get; }
    public BuffKind? Buff { get; }      // null — усиление не выпало
    public Rarity? ItemRarity { get; }  // null — предмет не выпал
    public bool HasItem { get; }
}
```

- Сам предмет здесь не строится: по `ItemRarity` его соберёт вызывающий через `ItemGenerator.Generate` ([[ItemGenerator]]) с базой из `LootRoller.PickBase` и уровнем, равным ступени сложности.
- `BuffKind?` и `Rarity?` — значения, которых может не быть, как `std::optional` в C++.
- `record` с явным конструктором: сравнение по значению пишет компилятор (на нём держится проверка «одно зерно — один результат»), а `with { ... }` не обходит проверки.

Проверки конструктора: золото меньше нуля, `buff` или `itemRarity` вне перечисления — `ArgumentOutOfRangeException`.

Связанные: [[BuffKind]], [[Rarity]], [[Добыча с монстров]].

## Тесты

`tests/Items/LootDropTests.cs`.
