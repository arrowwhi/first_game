---
tags: [модель]
---

# AffixRoll

Бонус, который уже выпал на конкретном предмете. Неизменяемая запись `Game.Core.Items.AffixRoll`, файл `core/Items/AffixRoll.cs`.

```csharp
public sealed record AffixRoll
{
    public AffixRoll(string affixId, StatId stat, ModifierKind kind, float value);
}
```

| Поле | Смысл |
|---|---|
| `AffixId` | Id бонуса из набора, [[AffixSpec]] |
| `Stat` | какую характеристику меняет, [[StatId]] |
| `Kind` | прибавка или процент, `ModifierKind` из [[Modifier]] |
| `Value` | итоговое значение, **уже с учётом уровня** предмета |

Случайные бонусы создаёт [[ItemGenerator]], у именного предмета они задаются вручную. Каждый бонус надетого предмета превращается в один [[Modifier]], см. [[ItemInstance]].

`Stat` и `Kind` хранятся в самой записи, а не берутся из `AffixSpec` по Id: так предмет не зависит от набора бонусов после создания.

Проверки: пустой Id — `ArgumentException`; `Stat` или `Kind` вне перечисления, `Value` равно `NaN` или бесконечности — `ArgumentOutOfRangeException`.
