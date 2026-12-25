---
tags: [модель]
---

# EquipRefusal

Почему предмет нельзя надеть в место. Перечисление `Game.Core.Items.EquipRefusal`, файл `core/Items/EquipRefusal.cs`. Его возвращает `Equipment.CheckEquip` ([[Equipment]]) и перегрузка `ItemTransfer.EquipFromBackpack(..., out EquipRefusal reason)` ([[ItemTransfer]]); по нему экран лагеря пишет причину отказа ([[InventoryScreen]]).

| Имя | Число | Когда |
|---|---|---|
| `None` | 0 | надеть можно |
| `WrongSlot` | 1 | тип предмета не подходит к месту ([[EquipSlot]]) |
| `AlreadyEquipped` | 2 | этот экземпляр уже надет; у `EquipFromBackpack` — ещё и «прежний предмет места уже лежит в рюкзаке» |
| `WrongClass` | 3 | оружие или щит чужого класса ([[HeroClassId]]) |
| `NoShieldSlot` | 4 | щит, а у класса героя нет слота щита |

Проверки идут в этом порядке: место, уже надет, слот щита, класс. Поэтому щит воина у лучника даёт `NoShieldSlot`, а не `WrongClass`.

Число в файлы не пишется; явные числа — по общему правилу перечислений Core.
