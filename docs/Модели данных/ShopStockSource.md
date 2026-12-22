---
tags: [модель]
---

# ShopStockSource

Из чего магазин собирает ассортимент: базы предметов и для каждой базы свой набор бонусов. Класс `Game.Core.Progression.ShopStockSource`, файл `core/Progression/ShopStockSource.cs`.

```csharp
public sealed class ShopStockSource
{
    public ShopStockSource(IEnumerable<ItemBaseSpec> bases,
        Func<ItemBaseSpec, IReadOnlyList<AffixSpec>?> affixesFor);

    public IReadOnlyList<ItemBaseSpec> Bases { get; }
    public IReadOnlyList<AffixSpec> AffixesAt(int index);
}
```

- Набор бонусов привязан к **базе**, а не к типу предмета ([[ItemSlot]]): у оружия набор свой на каждый тип (меч, лук, посох), и по слоту его не выбрать. Поэтому прежняя перегрузка `Shop.Restock` со словарём «слот → набор» для данных игры не годится.
- `affixesFor` вызывается по разу на каждую базу при создании; `null` или пустой список — у предметов базы бонусов нет. Наборы копируются: источник не зависит от того, что потом станет со списками вызывающего.
- Пустой список баз — `ArgumentException`, `null` среди баз — `ArgumentNullException`.

Слой Godot собирает источник одной строкой из [[ItemDatabaseDef]], не меняя его:

```csharp
var source = new ShopStockSource(itemDatabase.BaseSpecs(), itemDatabase.AffixesFor);
```

`AffixesFor` — метод ресурса, он подставляется как делегат без лямбды (как указатель на функцию-член, связанный с объектом). Новый интерфейс справочника не понадобился: [[IItemCatalog]] ищет по Id для загрузки, а перечислять базы и наборы умеет сам `ItemDatabaseDef`.

Кто пользуется: [[Shop]] (`Restock`), [[HeroProfile]] (`RestockShop`). Как работает: [[Магазин и цены]].

## Тесты

`tests/Progression/ShopTests.cs`: наборы по базам, записанный заранее ассортимент при фиксированном зерне для источника и для перегрузки по слотам, проверки аргументов и копия наборов.
