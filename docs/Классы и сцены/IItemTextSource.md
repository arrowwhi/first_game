---
tags: [класс, интерфейс]
---

# IItemTextSource

Поставщик отображаемых названий предметов для виджетов. Интерфейс `Game.Shared.IItemTextSource`, файл `shared/ui/IItemTextSource.cs`.

```csharp
string? BaseName(string baseId);   // «Меч»
string? AffixName(string affixId); // «Сила»
string? NamedName(string namedId) => null; // «Клинок первого рассвета»; шаг 11
string? ClassName(HeroClass heroClass) => null; // «Лучник»; шаг 13
```

`NamedName` — метод интерфейса с телом по умолчанию (C# 8): поставщик, написанный до шага 11, его не объявляет и отвечает «названия нет». Название именного предмета ([[Именные предметы]]) заменяет название базы; без него виджет показывает `NamedId`.

`ClassName` устроен так же (шаг 13, [[Классы героя]]): имя класса героя для строки «Класс: …» подсказки; без него виджет показывает имя числа [[HeroClass]].

`null` или пустая строка — названия нет, виджет показывает Id ([[ItemTextFormat]] `ItemName`, `AffixName`).

Зачем: названия лежат в ресурсах предметов (`DisplayName` у [[ItemBaseDef]] и [[AffixDef]]), а общий слой `shared/` не ссылается на `features/`. Поэтому виджет знает только интерфейс, а реализует его слой предметов.

## ItemDatabaseTexts

Реализация: `Game.Items.ItemDatabaseTexts`, файл `features/items/ItemDatabaseTexts.cs`. Обычный класс C#, не узел. Конструктор принимает [[ItemDatabaseDef]] и необязательный список классов ([[HeroClassDef]], с шага 13: лагерь передаёт `Session.Classes`, тестовые сцены — `ProfileRulesDef.Classes`) и один раз собирает словари «Id → DisplayName» по всем базам, всем бонусам из всех восьми наборов и из именных предметов, и по именным предметам ([[NamedItemDef]]), а также «класс → Title» по классам; пустые элементы пропускает. Ресурс только читает.

Экран создаёт его и передаёт в подсказку: `tooltip.Setup(new ItemDatabaseTexts(database, classes))` ([[ItemTooltip]]). Свойство интерфейсного типа в инспектор не экспортируется, поэтому подключение только из кода.
