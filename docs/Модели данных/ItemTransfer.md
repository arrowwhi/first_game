---
tags: [модель]
---

# ItemTransfer

Переносы между рюкзаком и экипировкой. Статический класс `Game.Core.Items.ItemTransfer`, файл `core/Items/ItemTransfer.cs`.

```csharp
public static class ItemTransfer
{
    public static bool EquipFromBackpack(Equipment equipment, Backpack backpack, int index, EquipSlot slot);
    public static bool EquipFromBackpack(Equipment equipment, Backpack backpack, int index, EquipSlot slot,
        out EquipRefusal reason);
    public static bool UnequipToBackpack(Equipment equipment, Backpack backpack, EquipSlot slot);
}
```

Каждая операция **атомарна**: сначала проверяется всё, и при отказе (`false`) не меняются ни [[Equipment]], ни [[Backpack]], ни [[StatBlock]], событий нет.

**Ограничение.** Атомарность держится, только пока подписчики событий экипировки, рюкзака и `StatBlock` не меняют рюкзак и экипировку во время переноса. Перенос — два шага (экипировка, потом рюкзак), а обработчик события первого шага может сделать второй невозможным: например, занять последнюю ячейку рюкзака или сдвинуть ячейки. Это нарушение инварианта: метод бросает `InvalidOperationException`, а первый шаг остаётся сделанным.

## Надеть из рюкзака

`EquipFromBackpack(equipment, backpack, index, slot)`:

- предмет из ячейки `index` надевается в `slot` и уходит из рюкзака;
- если место было занято, прежний предмет встаёт **в ту же ячейку**; иначе следующие ячейки сдвигаются. Поэтому замена работает и в полном рюкзаке;
- отказ: `Equipment.CheckEquip` не `None` (тип не подходит, экземпляр уже надет, нет слота щита, чужой класс — [[EquipRefusal]]) или прежний предмет уже лежит в рюкзаке (`AlreadyEquipped`). Перегрузка с `out EquipRefusal reason` отдаёт причину: по ней экран лагеря пишет, почему не надел ([[Экран экипировки и рюкзака]]);
- номер ячейки вне `[0, Count)` — `ArgumentOutOfRangeException`.

## Снять в рюкзак

`UnequipToBackpack(equipment, backpack, slot)`:

- предмет снимается и кладётся в конец рюкзака;
- отказ: место пусто, рюкзак полон или этот экземпляр уже лежит в рюкзаке.

## Порядок событий

При успехе сначала меняется экипировка (события [[StatBlock]] и `Equipment`), затем рюкзак (`Backpack.Changed`). В обработчике события экипировки рюкзак ещё старый.

## Чего здесь нет

Перенос внутри одного контейнера — не забота `ItemTransfer`: перестановка ячеек рюкзака — `Backpack.Swap` и `Backpack.Move` ([[Backpack]]), обмен оружия между местами — `Equipment.TrySwap` ([[Equipment]]). Экран лагеря сочетает все эти операции: [[Экран экипировки и рюкзака]].
