---
tags: [модель]
---

# IItemCatalog

Справочник данных предметов для загрузки: базы и бонусы по Id. Интерфейс `Game.Core.Save.IItemCatalog`, файл `core/Save/IItemCatalog.cs`; простая реализация на словарях — класс `ItemCatalog`, файл `core/Save/ItemCatalog.cs`.

```csharp
public interface IItemCatalog
{
    bool TryGetBase(string id, out ItemBaseSpec itemBase);
    bool TryGetAffix(string id, out AffixSpec affix);
}

public sealed class ItemCatalog : IItemCatalog
{
    public ItemCatalog(IEnumerable<ItemBaseSpec> bases, IEnumerable<AffixSpec> affixes);
}
```

- Сохранение ([[SaveData]]) хранит у предмета только Id базы и Id бонусов. Числа базы ([[ItemBaseSpec]]), характеристика и вид бонуса ([[AffixSpec]]) берутся отсюда при загрузке ([[SaveMapper]]`.Restore`).
- `false` — такого Id нет в данных. Загрузка тогда пропускает предмет или бонус с предупреждением ([[SaveWarning]]).
- `ItemCatalog` копирует списки в словари. Повторный Id — `ArgumentException`, `null` в списке — `ArgumentNullException`.

Из ресурсов справочник собирает `ItemDatabaseDef.BuildCatalog()` ([[ItemDatabaseDef]]): готовый `ItemCatalog` со всеми базами и бонусами. Его собирает при запуске и читает при загрузке [[Session]].

## Тесты

`tests/Save/ItemCatalogTests.cs`.
