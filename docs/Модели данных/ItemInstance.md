---
tags: [модель]
---

# ItemInstance

Конкретный предмет: база, уровень, редкость и выпавшие бонусы. Неизменяемый класс `Game.Core.Items.ItemInstance`, файл `core/Items/ItemInstance.cs`.

```csharp
public sealed class ItemInstance
{
    public ItemInstance(ItemBaseSpec itemBase, int level, Rarity rarity, IEnumerable<AffixRoll> affixes);
    public ItemInstance(ItemBaseSpec itemBase, int level, Rarity rarity, IEnumerable<AffixRoll> affixes,
        string? namedId);

    public string? NamedId { get; }
    public bool IsNamed { get; }

    public IReadOnlyList<Modifier> Modifiers();
}
```

| Член | Смысл |
|---|---|
| `Base` | база, [[ItemBaseSpec]] |
| `Level` | уровень предмета, не меньше 1 |
| `Rarity` | редкость, [[Rarity]] |
| `Affixes` | выпавшие бонусы, [[AffixRoll]], только для чтения |
| `NamedId`, `IsNamed` | Id именного предмета ([[NamedItemSpec]]) или `null` у обычного; шаг 11 |
| `Slot`, `WeaponType`, `HeroClass` | из базы (`HeroClass` — шаг 13, [[HeroClassId]]) |
| `Damage`, `Armor`, `ShieldDurability` | из базы с учётом уровня (`AtLevel`) |
| `AttackSpeed`, `Range`, `BlockAngle` | из базы, от уровня не зависят |
| `Modifiers()` | модификаторы, которые предмет даёт надетым, см. ниже |

Случайный предмет собирает [[ItemGenerator]]. Именной собирает `NamedItemSpec.Create(level)` ([[NamedItemSpec]]) конструктором с `namedId`: бонусы заданы вручную, признак `NamedId` нужен показу и сохранению ([[Именные предметы]]). Конструктор с четырьмя параметрами делегирует пятому с `namedId = null` (`: this(...)`, как делегирующий конструктор C++11).

## Почему класс, а не record

Предмет служит источником (`Source`) своих [[Modifier]], а [[StatBlock]] снимает модификаторы по ссылке на источник. Два предмета с одинаковыми полями — два разных предмета. У `record` сравнение по значению, и они оказались бы «равны»; у обычного класса сравнение по ссылке, как у указателей в C++.

## Модификаторы

`Modifiers()` возвращает список, собранный один раз в конструкторе. Источник у всех модификаторов — этот экземпляр.

1. У шлема, нагрудника и сапог — броня: `Armor`, прибавка (`Flat`), значение `Armor` с учётом уровня.
2. У щита — прочность: `ShieldDurability`, прибавка, значение с учётом уровня.
3. Затем по одному модификатору на каждый бонус, в порядке бонусов.

Урон, скорость атаки и дальность оружия модификаторами **не становятся**: это поля предмета, их прочитает оружие. Как модификаторы попадают на героя: [[Экипировка и бонусы предметов]].

## Проверки

- `itemBase`, `affixes` или элемент `affixes` равен `null` — `ArgumentNullException`;
- уровень меньше 1, редкость вне перечисления — `ArgumentOutOfRangeException`;
- два бонуса с одним `AffixId` — `ArgumentException`;
- `namedId` пустой или из пробелов — `ArgumentException` (обычный предмет — `null`).

Число бонусов с редкостью **не сверяется** (принятое решение): правило «сколько бонусов у редкости» относится к генератору, а именной предмет может его нарушать. Список бонусов копируется: правка списка вызывающего предмет не меняет.

## Показ и сравнение

Главные свойства списком: `slot.MainProperties()` и `item.ValueOf(property)` ([[ItemProperty]]). Разница с надетым: [[ItemComparison]]. В интерфейсе предмет показывают [[ItemCell]] и [[ItemTooltip]], они только читают его.

## Сохранение

Предмет сохраняется в JSON по Id базы, уровню, редкости, бонусам и `namedId` у именного ([[SaveData]], [[SaveMapper]]).
