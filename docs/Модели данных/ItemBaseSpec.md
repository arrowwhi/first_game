---
tags: [модель]
---

# ItemBaseSpec

База предмета: тип, класс и главное свойство на уровне 1. Неизменяемая запись `Game.Core.Items.ItemBaseSpec`, файл `core/Items/ItemBaseSpec.cs`.

```csharp
public sealed record ItemBaseSpec
{
    public ItemBaseSpec(
        string id, ItemSlot slot, float levelGrowth,
        WeaponType? weaponType = null, float damage = 0f, float attackSpeed = 0f, float range = 0f,
        float armor = 0f, float shieldDurability = 0f, float blockAngle = 0f,
        HeroClass heroClass = HeroClass.None);

    public float AtLevel(float value, int level);
}
```

| Поле | У какого типа | Растёт с уровнем |
|---|---|---|
| `Id` | у всех; у будущего ресурса равен имени файла | — |
| `Slot` | тип предмета, [[ItemSlot]] | — |
| `LevelGrowth` | у всех: доля роста за уровень | — |
| `HeroClass` | оружие и щит — обязательно ([[HeroClass]], шаг 13); остальные — только `None` | — |
| `WeaponType` | только оружие, [[WeaponType]] | — |
| `Damage` | только оружие | да |
| `AttackSpeed` | только оружие, ударов в секунду | нет |
| `Range` | только оружие, метры | нет |
| `Armor` | шлем, нагрудник, сапоги | да |
| `ShieldDurability` | только щит | да |
| `BlockAngle` | только щит, градусы | нет |

Поля чужого типа равны нулю (`WeaponType` — `null`). У амулета главного свойства нет.

## Рост за уровень

`AtLevel(value, level)` = `value × (1 + LevelGrowth × (level − 1))`. На уровне 1 число равно базовому, `LevelGrowth = 0` — числа от уровня не зависят. По этой же формуле растут значения бонусов предмета этой базы, см. [[Генерация предметов]]. Рост задаётся в данных базы.

**Принятое решение:** с уровнем растут только «силовые» числа — урон, броня, прочность щита и бонусы. Скорость атаки, дальность и угол блока от уровня не зависят: иначе дальность меча росла бы без предела. В `DESIGN.md` сказано «от уровня растут все числа», это расхождение отмечено как открытое.

## Проверки

Конструктор бросает исключение с именем параметра, если:

- `Id` пустой (`ArgumentException`);
- `Slot` или `WeaponType` — число вне перечисления (`ArgumentOutOfRangeException`);
- `LevelGrowth` отрицательный, `NaN` или бесконечность (`ArgumentOutOfRangeException`);
- у оружия нет `WeaponType` (`ArgumentException`), а урон, скорость или дальность не больше нуля или не конечны (`ArgumentOutOfRangeException`);
- у брони броня отрицательная или не конечна (`ArgumentOutOfRangeException`); броня 0 допустима;
- у щита прочность не больше нуля или угол вне `(0, 360]` (`ArgumentOutOfRangeException`);
- задано поле чужого типа: `WeaponType` не у оружия, броня у амулета и т. п. (`ArgumentException`);
- `HeroClass` вне перечисления (`ArgumentOutOfRangeException`), у оружия или щита класса нет, у брони или амулета класс есть (`ArgumentException`). Эта проверка последняя: прежние ошибки данных называются как раньше.

Запись объявлена с явным конструктором и свойствами только для чтения, как [[AbilitySpec]]: выражение `with { ... }` не создаст запись в обход проверок.

## Откуда приходит

Ресурс [[ItemBaseDef]] отдаёт эту запись через `ToSpec()`, экземпляры лежат в `data/items/bases/`. База оружия ссылается на [[WeaponDef]]: тип, урон, скорость атаки и дальность берутся оттуда. База щита ссылается на [[ShieldDef]] (угол блока), прочность — своё поле базы. Черновые числа баз — в [[ItemBaseDef]].
