---
tags: [модель]
---

# Equipment

Надетые предметы героя и их влияние на характеристики. Класс `Game.Core.Items.Equipment`, файл `core/Items/Equipment.cs`.

```csharp
public sealed class Equipment
{
    public Equipment(StatBlock stats);

    public HeroClass Class { get; }
    public bool HasShieldSlot { get; }
    public EquipSlot ActiveWeapon { get; }
    public ItemInstance? ActiveWeaponItem { get; }
    public bool IsShieldActive { get; }

    public ItemInstance? Get(EquipSlot slot);
    public EquipSlot? SlotOf(ItemInstance item);
    public EquipRefusal CheckEquip(ItemInstance item, EquipSlot slot);
    public bool CanEquip(ItemInstance item, EquipSlot slot);
    public static EquipRefusal ClassRefusal(ItemInstance item, HeroClass heroClass, bool hasShieldSlot);
    public bool TryEquip(ItemInstance item, EquipSlot slot, out ItemInstance? previous);
    public ItemInstance? Unequip(EquipSlot slot);
    public void SetActiveWeapon(EquipSlot slot);
    public bool TrySwap(EquipSlot a, EquipSlot b);
    public EquipSlot PreferredSlot(ItemInstance item);
    public IReadOnlyList<ItemInstance> ActiveItems();

    public event Action<EquipSlot, ItemInstance?>? SlotChanged;
    public event Action<EquipSlot>? ActiveWeaponChanged;
    public event Action<bool>? ShieldActiveChanged;
}
```

| Член | Смысл |
|---|---|
| `Class` | класс героя ([[HeroClass]], шаг 13); `None` — класс не задан, проверки класса нет |
| `HasShieldSlot` | есть ли у класса слот щита; по умолчанию `true` |
| `ActiveWeapon` | какое место для оружия в руках, вначале `Weapon1` |
| `ActiveWeaponItem` | предмет в активном месте; `null` — руки пусты |
| `IsShieldActive` | щит надет и его модификаторы действуют |
| `Get(slot)` | что лежит в месте ([[EquipSlot]]) |
| `SlotOf(item)` | где надет этот экземпляр (по ссылке) |
| `CheckEquip(item, slot)` | почему нельзя надеть ([[EquipRefusal]]); `None` — можно. Порядок проверок: место, уже надет, слот щита, класс |
| `CanEquip(item, slot)` | `CheckEquip(item, slot) == None` |
| `ClassRefusal(item, класс, есть слот щита)` | только проверка класса и слота щита, без места; ей пользуются смена класса и загрузка |
| `TryEquip(item, slot, out previous)` | надеть; прежний предмет снимается и отдаётся в `previous` |
| `Unequip(slot)` | снять; возвращает снятый или `null` |
| `SetActiveWeapon(slot)` | сделать активным `Weapon1` или `Weapon2`, даже пустое |
| `TrySwap(a, b)` | поменять местами содержимое двух мест (на деле — двух мест для оружия); одно может быть пустым |
| `PreferredSlot(item)` | куда надеть предмет одним действием (двойной щелчок в лагере); ничего не меняет |
| `ActiveItems()` | надетые предметы, чьи модификаторы сейчас действуют, в порядке мест: все, кроме щита без оружия ближнего боя в руках. Новый список на каждый вызов. Читает [[HeroStatsMirror]] (шаг 9) |

Пара `bool TryXxx(..., out x)` — обычный приём .NET для операций, которые могут не получиться. `out`-параметр — второй результат метода, примерно как `T*&` в C++, который функция обязана заполнить.

## Отказы и исключения

- **Отказ** (`false`, ничего не меняется, событий нет): тип предмета не подходит к месту; этот экземпляр уже надет где угодно, в том числе в этом же месте; щит у класса без слота щита; оружие или щит чужого класса.
- **Класс** ставит только [[HeroProfile]] (`internal SetClass(класс, есть слот щита)`, при создании профиля и при смене класса). Содержимое мест `SetClass` не меняет: если там лежит то, что новый класс не принимает, — `InvalidOperationException`; снять такое — забота профиля ([[Классы героя]]).
- **Исключение**: `null`, место вне перечисления (`ArgumentOutOfRangeException`), `SetActiveWeapon` с местом не для оружия (`ArgumentOutOfRangeException`).

## Обмен мест и место по умолчанию

`TrySwap(a, b)` меняет содержимое двух мест одной операцией: предмет из `a` переходит в `b`, из `b` — в `a`; одно из мест может быть пустым (тогда предмет просто переходит). Отказ (`false`, ничего не меняется, событий нет): одно и то же место, оба пусты, предмет не подходит к месту, куда переходит, или классу. Поэтому на деле меняются только `Weapon1` и `Weapon2`: у остальных типов место одно. Модификаторы обоих предметов остаются на [[StatBlock]], но может переключиться щит: **активным остаётся то же место**, а оружие в нём другое. События: `SlotChanged(a, …)`, затем `SlotChanged(b, …)`, затем `ShieldActiveChanged`, если щит переключился; характеристики — одной пакетной правкой.

`PreferredSlot(item)` отвечает, куда предмет наденется двойным щелчком:

- не оружие — в единственное место своего типа, занято оно или нет (тогда прежний предмет снимется);
- оружие — в активное место, если оно пусто; иначе во второе место для оружия, если пусто оно; если заняты оба — в активное.

## Модификаторы и правило щита

Экипировка вешает модификаторы надетых предметов ([[ItemInstance]], `Modifiers()`) на [[StatBlock]] и снимает их через `RemoveBySource(item)`. Щит действует, только если в активном месте лежит оружие ближнего боя ([[WeaponType]] `Melee`). Подробно, со всеми переходами: [[Экипировка и бонусы предметов]].

## События

Обычные `event Action<...>` сборки логики. Приходят после того, как операция применена целиком, включая характеристики: в обработчике `StatBlock` уже новый.

- `SlotChanged(slot, item)` — содержимое места изменилось; `item == null` — место опустело.
- `ActiveWeaponChanged(slot)` — активным стало другое место. Повторный выбор того же места события не даёт.
- `ShieldActiveChanged(active)` — модификаторы щита включились или выключились.

Порядок внутри одной операции: сперва события [[StatBlock]] (одна пакетная правка, по событию на изменившуюся характеристику), затем `SlotChanged` или `ActiveWeaponChanged`, затем `ShieldActiveChanged`. `TrySwap` даёт два `SlotChanged` за одну операцию: в обработчике первого оба места уже новые.

## Что изменится

Сделано на шаге 9: экипировка профиля действует на героя в заходе через [[HeroStatsMirror]] и [[HeroProfileBinder]], надевать в заходе можно отладочными командами [[DebugPanel]] ([[Герой на профиле]]). Экран лагеря с перетаскиванием сделан отдельно ([[InventoryScreen]], [[Экран экипировки и рюкзака]]); в лагерь и в сохранение он ещё не подключён (план шага 10).
