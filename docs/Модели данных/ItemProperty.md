---
tags: [модель]
---

# ItemProperty

Главное свойство предмета — число, которое задаёт база. Перечисление `Game.Core.Items.ItemProperty`, файл `core/Items/ItemProperty.cs`. Числа явные, как у остальных перечислений Core; в данных и сохранениях не хранится.

| Имя | Число | Поле [[ItemInstance]] | Растёт с уровнем |
|---|---|---|---|
| `Damage` | 1 | `Damage` | да |
| `AttackSpeed` | 2 | `AttackSpeed`, ударов в секунду | нет |
| `Range` | 3 | `Range`, м | нет |
| `Armor` | 4 | `Armor` | да |
| `ShieldDurability` | 5 | `ShieldDurability` | да |
| `BlockAngle` | 6 | `BlockAngle`, градусы | нет |

## ItemPropertyExtensions

- `slot.MainProperties()` — свойства типа предмета ([[ItemSlot]]) по возрастанию числа: оружие — урон, скорость атаки, дальность; шлем, нагрудник, сапоги — броня; щит — прочность и угол блока; амулет — пусто. Число вне перечисления — `ArgumentOutOfRangeException`.
- `item.ValueOf(property)` — значение у предмета; свойство чужого типа равно нулю, как поле базы.

Нужно, чтобы подсказка ([[ItemTooltip]]) и сравнение ([[ItemComparison]]) обходили свойства списком, а не перечисляли поля вручную. Замысел: `DESIGN.md`, 6.3, «Генерация предметов».
