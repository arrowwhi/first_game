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
    public int FreeSlots { get; }
    public IReadOnlyList<ItemInstance> Items { get; }

    public bool Contains(ItemInstance item);
    public int IndexOf(ItemInstance item);
    public bool TryAdd(ItemInstance item);
    public bool Remove(ItemInstance item);
    public ItemInstance RemoveAt(int index);
    public bool Swap(int a, int b);
    public bool Move(int from, int to);

    public event Action? Changed;
}
```

- **Список без пустых ячеек.** Предметы идут подряд, удаление сдвигает следующие.
- **Вместимость** по умолчанию 20 (`DESIGN.md`, раздел 9), не меньше 1.
- **Один экземпляр** ([[ItemInstance]], по ссылке) лежит не больше одного раза. Два разных предмета с одинаковыми полями помещаются оба.
- `TryAdd` кладёт в конец. **Отказ** (`false`, ничего не меняется, события нет): рюкзак полон или экземпляр уже лежит.
- `FreeSlots` — свободных ячеек, `Capacity − Count`, но не меньше 0 (шаг 13).
- **Переполнение** (шаг 13). Загрузка сохранения не теряет предметы: что не влезло, кладётся сверх вместимости `internal`-методом `AddOverflow` ([[SaveMapper]], предупреждение `BackpackOverflow`). Тогда `Count > Capacity`, `IsFull` истинно и `TryAdd` отказывает, пока игрок не освободит место; остальные методы работают как обычно. Экраны лагеря показывают все предметы ([[InventoryScreen]], [[ShopScreen]]).
- `null` вместо предмета — `ArgumentNullException` во всех методах, даже в полном рюкзаке.
- `Remove(item)` возвращает `false`, если предмета нет. `RemoveAt(index)` с номером вне `[0, Count)` бросает `ArgumentOutOfRangeException`.
- `Items` — обёртка только для чтения над внутренним списком (`AsReadOnly()`): не копия, видит все изменения, но привести её обратно к `List` и поменять нельзя.
- `Swap(a, b)` меняет местами предметы двух ячеек, `Move(from, to)` переносит предмет в ячейку `to`, сдвигая предметы между ними (как удаление и вставка; `Move(i, Count - 1)` — в конец). Число предметов не меняется, поэтому оба работают и в полном рюкзаке. Одна и та же ячейка — `false`, ничего не меняется, события нет. Номер вне `[0, Count)` — `ArgumentOutOfRangeException`, тоже без изменений. Нужны экрану [[InventoryScreen]] для перестановки перетаскиванием.
- `Changed` приходит после каждого изменения, один раз на вызов (у `Swap` и `Move` тоже один).

Внутри сборки есть ещё `ReplaceAt(index, item)` с модификатором `internal` (виден только внутри `Game.Core`, примерно как `friend` для всей библиотеки): им пользуется [[ItemTransfer]], чтобы прежний надетый предмет встал в ячейку надетого.

Перенос между рюкзаком и экипировкой: [[ItemTransfer]], [[Экипировка и бонусы предметов]]. Экран в лагере: [[Экран экипировки и рюкзака]].

## Что изменится

Сделано на шаге 9: найденные в заходе предметы попадают в рюкзак профиля ([[Добыча с монстров]]), отладочные команды [[DebugPanel]] снимают в него предметы и надевают из него ([[Герой на профиле]]). Рюкзак входит в профиль, который держит [[Session]], и в сохранение.
