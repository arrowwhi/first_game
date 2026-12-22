---
tags: [модель]
---

# NamedItemSpec

Описание именного предмета: Id, база, редкость и бонусы с значениями на уровне 1. Неизменяемый класс `Game.Core.Items.NamedItemSpec`, файл `core/Items/NamedItemSpec.cs`. Шаг 11. Приходит из ресурса [[NamedItemDef]] через `ToSpec()`. Как работает: [[Именные предметы]].

```csharp
public sealed class NamedItemSpec
{
    public NamedItemSpec(string id, ItemBaseSpec itemBase, Rarity rarity, IEnumerable<AffixRoll> affixes);

    public string Id { get; }
    public ItemBaseSpec Base { get; }
    public Rarity Rarity { get; }
    public IReadOnlyList<AffixRoll> Affixes { get; }   // значения на уровне 1

    public ItemInstance Create(int level);
}
```

## Create

Строит [[ItemInstance]] уровня `level` с признаком `NamedId = Id`. Значение каждого бонуса растёт с уровнем по правилу базы: `Base.AtLevel(значение, level)`, как урон и броня ([[ItemBaseSpec]]). Случайности нет: один уровень даёт одинаковые числа. Каждый вызов даёт новый экземпляр, потому что предмет — источник своих [[Modifier]] и сравнивается по ссылке.

Уровень вызывающий берёт тот же, что у обычной добычи: ступень сложности захода ([[Добыча с монстров]]).

## Проверки

- пустой или из пробелов `id` — `ArgumentException`;
- `itemBase`, `affixes` или элемент `affixes` равен `null` — `ArgumentNullException`;
- редкость вне перечисления — `ArgumentOutOfRangeException`;
- два бонуса с одним `AffixId` — `ArgumentException`.

Число бонусов с редкостью не сверяется, как у [[ItemInstance]]: именной может нарушать правило генератора (у амулета глубокого колодца четыре бонуса при эпической редкости). Бонусы не обязаны входить в набор слота ([[ItemDatabaseDef]]). Список копируется.

## Тесты

`tests/Items/NamedItemSpecTests.cs`: значения, `Create` на уровнях 1 и 4, модификаторы, новый экземпляр на вызов, четыре бонуса, копия списка, отказы.
