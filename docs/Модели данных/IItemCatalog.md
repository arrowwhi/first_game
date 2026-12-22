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
    bool TryGetNamed(string id, out NamedItemSpec named) { named = null; return false; }   // шаг 11
}

public sealed class ItemCatalog : IItemCatalog
{
    public ItemCatalog(IEnumerable<ItemBaseSpec> bases, IEnumerable<AffixSpec> affixes);
    public ItemCatalog(IEnumerable<ItemBaseSpec> bases, IEnumerable<AffixSpec> affixes,
        IEnumerable<NamedItemSpec> named);
}
```

- Сохранение ([[SaveData]]) хранит у предмета только Id базы и Id бонусов. Числа базы ([[ItemBaseSpec]]), характеристика и вид бонуса ([[AffixSpec]]) берутся отсюда при загрузке ([[SaveMapper]]`.Restore`).
- `false` — такого Id нет в данных. Загрузка тогда пропускает предмет или бонус с предупреждением ([[SaveWarning]]).
- `TryGetNamed` — именной предмет ([[NamedItemSpec]]) по `namedId` из сохранения. Это метод интерфейса с телом по умолчанию (C# 8): реализация, написанная до шага 11, его не объявляет и отвечает «именных нет». В C++ ближе всего виртуальная функция с телом в базовом классе, только здесь «базовый класс» — интерфейс.
- `ItemCatalog` копирует списки в словари. Повторный Id — `ArgumentException`, `null` в списке — `ArgumentNullException`.

Из ресурсов справочник собирает `ItemDatabaseDef.BuildCatalog()` ([[ItemDatabaseDef]]): готовый `ItemCatalog` со всеми базами, бонусами (вместе с бонусами именных) и именными предметами. Его собирает при запуске и читает при загрузке [[Session]].

## Тесты

`tests/Save/ItemCatalogTests.cs`.
