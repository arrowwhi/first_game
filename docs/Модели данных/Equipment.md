---
tags: [модель]
---

# Equipment

Надетые предметы героя и их влияние на характеристики. Класс `Game.Core.Items.Equipment`, файл `core/Items/Equipment.cs`.

```csharp
public sealed class Equipment
{
    public Equipment(StatBlock stats);

    public EquipSlot ActiveWeapon { get; }
    public ItemInstance? ActiveWeaponItem { get; }
    public bool IsShieldActive { get; }

    public ItemInstance? Get(EquipSlot slot);
    public EquipSlot? SlotOf(ItemInstance item);
    public bool CanEquip(ItemInstance item, EquipSlot slot);
    public bool TryEquip(ItemInstance item, EquipSlot slot, out ItemInstance? previous);
    public ItemInstance? Unequip(EquipSlot slot);
    public void SetActiveWeapon(EquipSlot slot);

    public event Action<EquipSlot, ItemInstance?>? SlotChanged;
    public event Action<EquipSlot>? ActiveWeaponChanged;
    public event Action<bool>? ShieldActiveChanged;
}
```

| Член | Смысл |
|---|---|
| `ActiveWeapon` | какое место для оружия в руках, вначале `Weapon1` |
| `ActiveWeaponItem` | предмет в активном месте; `null` — руки пусты |
| `IsShieldActive` | щит надет и его модификаторы действуют |
| `Get(slot)` | что лежит в месте ([[EquipSlot]]) |
| `SlotOf(item)` | где надет этот экземпляр (по ссылке) |
| `CanEquip(item, slot)` | тип подходит к месту и экземпляр ещё нигде не надет |
| `TryEquip(item, slot, out previous)` | надеть; прежний предмет снимается и отдаётся в `previous` |
| `Unequip(slot)` | снять; возвращает снятый или `null` |
| `SetActiveWeapon(slot)` | сделать активным `Weapon1` или `Weapon2`, даже пустое |

Пара `bool TryXxx(..., out x)` — обычный приём .NET для операций, которые могут не получиться. `out`-параметр — второй результат метода, примерно как `T*&` в C++, который функция обязана заполнить.

## Отказы и исключения

- **Отказ** (`false`, ничего не меняется, событий нет): тип предмета не подходит к месту; этот экземпляр уже надет где угодно, в том числе в этом же месте.
- **Исключение**: `null`, место вне перечисления (`ArgumentOutOfRangeException`), `SetActiveWeapon` с местом не для оружия (`ArgumentOutOfRangeException`).

## Модификаторы и правило щита

Экипировка вешает модификаторы надетых предметов ([[ItemInstance]], `Modifiers()`) на [[StatBlock]] и снимает их через `RemoveBySource(item)`. Щит действует, только если в активном месте лежит оружие ближнего боя ([[WeaponType]] `Melee`). Подробно, со всеми переходами: [[Экипировка и бонусы предметов]].

## События

Обычные `event Action<...>` сборки логики. Приходят после того, как операция применена целиком, включая характеристики: в обработчике `StatBlock` уже новый.

- `SlotChanged(slot, item)` — содержимое места изменилось; `item == null` — место опустело.
- `ActiveWeaponChanged(slot)` — активным стало другое место. Повторный выбор того же места события не даёт.
- `ShieldActiveChanged(active)` — модификаторы щита включились или выключились.

Порядок внутри одной операции: сперва события [[StatBlock]] (одна пакетная правка, по событию на изменившуюся характеристику), затем `SlotChanged` или `ActiveWeaponChanged`, затем `ShieldActiveChanged`.

## Что изменится

План на шаг 9: экипировка героя будет применяться к его характеристикам в слое Godot, надевать пока можно отладочной командой. На шаге 10 — экран лагеря с перетаскиванием и сохранение.
