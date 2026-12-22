---
tags: [модель]
---

# Backpack

Рюкзак: найденные и снятые предметы. Класс `Game.Core.Items.Backpack`, файл `core/Items/Backpack.cs`.

```csharp
public sealed class Backpack
{
    public const int DefaultCapacity = 20;

    public Backpack(int capacity = DefaultCapacity);

    public int Capacity { get; }
    public int Count { get; }
    public bool IsFull { get; }
    public IReadOnlyList<ItemInstance> Items { get; }

    public bool Contains(ItemInstance item);
    public int IndexOf(ItemInstance item);
    public bool TryAdd(ItemInstance item);
    public bool Remove(ItemInstance item);
    public ItemInstance RemoveAt(int index);

    public event Action? Changed;
}
```

- **Список без пустых ячеек.** Предметы идут подряд, удаление сдвигает следующие.
- **Вместимость** по умолчанию 20 (`DESIGN.md`, раздел 9), не меньше 1.
- **Один экземпляр** ([[ItemInstance]], по ссылке) лежит не больше одного раза. Два разных предмета с одинаковыми полями помещаются оба.
- `TryAdd` кладёт в конец. **Отказ** (`false`, ничего не меняется, события нет): рюкзак полон или экземпляр уже лежит.
- `null` вместо предмета — `ArgumentNullException` во всех методах, даже в полном рюкзаке.
- `Remove(item)` возвращает `false`, если предмета нет. `RemoveAt(index)` с номером вне `[0, Count)` бросает `ArgumentOutOfRangeException`.
- `Items` — обёртка только для чтения над внутренним списком (`AsReadOnly()`): не копия, видит все изменения, но привести её обратно к `List` и поменять нельзя.
- `Changed` приходит после каждого изменения.

Внутри сборки есть ещё `ReplaceAt(index, item)` с модификатором `internal` (виден только внутри `Game.Core`, примерно как `friend` для всей библиотеки): им пользуется [[ItemTransfer]], чтобы прежний надетый предмет встал в ячейку надетого.

Перенос между рюкзаком и экипировкой: [[ItemTransfer]], [[Экипировка и бонусы предметов]].

## Что изменится

План на шаг 9: найденные в заходе предметы будут попадать в рюкзак. Рюкзак входит в профиль, который держит [[Session]], и в сохранение.
