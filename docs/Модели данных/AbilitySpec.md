---
tags: [модель]
---

# AbilitySpec

Описание одной способности для правил выбора. Неизменяемая запись `Game.Core.Abilities.AbilitySpec`, файл `core/Abilities/AbilitySpec.cs`.

```csharp
public sealed record AbilitySpec
{
    public AbilitySpec(string id, AbilityKind kind, WeaponType? weapon, int maxTakes, float weight);
}
```

| Поле | Смысл |
|---|---|
| `Id` | строковый Id; у будущего ресурса равен имени файла |
| `Kind` | пассивная или применяемая, см. ниже |
| `Weapon` | тип оружия ([[WeaponType]]), к которому привязана способность; `null` — общая |
| `MaxTakes` | сколько раз можно взять за заход |
| `Weight` | вес в предложении: больше — чаще |

Эффекта способности в записи нет: она нужна только, чтобы решить, предлагать ли способность и можно ли её взять. Как запись используется: [[Выбор способности]].

`WeaponType?` у значимого типа — значение, которого может не быть, как `std::optional<WeaponType>` в C++.

## Проверки

Конструктор бросает исключение, если:

- `Id` пустой или из одних пробелов (`ArgumentException`);
- `MaxTakes` меньше 1 (`ArgumentOutOfRangeException`);
- `Weight` не больше нуля, `NaN` или бесконечность (`ArgumentOutOfRangeException`);
- способность применяемая, а `MaxTakes` не равен 1 (`ArgumentException`): повторное взятие применяемой не определено;
- `Kind` или `Weapon` — число вне перечисления (`ArgumentOutOfRangeException`).

Запись объявлена с явным конструктором и свойствами только для чтения, как [[CombatRules]]: выражение `with { ... }` не создаст запись в обход проверок.

## Предел взятий — это данные

По `DESIGN.md`, раздел 6.5, числовые способности берутся до трёх раз, меняющие механику — один раз; дополнительная жизнь (раздел 4) — до двух. В коде особых случаев по `Id` нет: всё задаётся полем `MaxTakes`.

## AbilityKind

Перечисление `Game.Core.Abilities.AbilityKind`, файл `core/Abilities/AbilityKind.cs`. Числа явные.

| Имя | Число | Что значит |
|---|---|---|
| `Passive` | 1 | взял, и работает |
| `Active` | 2 | встаёт в слот Q или E (см. [[RunAbilities]]) и тратит ману |

## Что изменится

План на шаг 8: ресурс `AbilityDef` в слое Godot будет отдавать эту запись через `ToSpec()`, экземпляры `.tres` лягут в `data/abilities/`.
