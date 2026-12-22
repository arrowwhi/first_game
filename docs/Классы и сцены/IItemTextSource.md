---
tags: [класс, интерфейс]
---

# IItemTextSource

Поставщик отображаемых названий предметов для виджетов. Интерфейс `Game.Shared.IItemTextSource`, файл `shared/ui/IItemTextSource.cs`.

```csharp
string? BaseName(string baseId);   // «Меч»
string? AffixName(string affixId); // «Сила»
```

`null` или пустая строка — названия нет, виджет показывает Id ([[ItemTextFormat]] `ItemName`, `AffixName`).

Зачем: названия лежат в ресурсах предметов (`DisplayName` у [[ItemBaseDef]] и [[AffixDef]]), а общий слой `shared/` не ссылается на `features/`. Поэтому виджет знает только интерфейс, а реализует его слой предметов.

## ItemDatabaseTexts

Реализация: `Game.Items.ItemDatabaseTexts`, файл `features/items/ItemDatabaseTexts.cs`. Обычный класс C#, не узел. Конструктор принимает [[ItemDatabaseDef]] и один раз собирает словари «Id → DisplayName» по всем базам и всем бонусам из всех восьми наборов (пустые элементы пропускает). Ресурс только читает.

Экран создаёт его и передаёт в подсказку: `tooltip.Setup(new ItemDatabaseTexts(database))` ([[ItemTooltip]]). Свойство интерфейсного типа в инспектор не экспортируется, поэтому подключение только из кода.
