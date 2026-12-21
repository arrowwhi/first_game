---
tags: [модель]
---

# AbilityOffer

Предложение способностей после волны. Статический класс `Game.Core.Abilities.AbilityOffer`, файл `core/Abilities/AbilityOffer.cs`.

```csharp
public static class AbilityOffer
{
    public const int DefaultSize = 3;

    public static IReadOnlyList<AbilitySpec> Roll(
        AbilityPool pool,
        RunAbilities run,
        IEnumerable<WeaponType> equippedWeapons,
        Random rng,
        int size = DefaultSize);
}
```

| Параметр | Смысл |
|---|---|
| `pool` | откуда выбирать, [[AbilityPool]] |
| `run` | что уже взято в заходе, [[RunAbilities]] |
| `equippedWeapons` | типы надетого оружия ([[WeaponType]]): от 0 до 2, могут совпадать |
| `rng` | генератор с зерном; другой случайности нет |
| `size` | сколько вариантов нужно; меньше нуля — `ArgumentOutOfRangeException` |

Результат — до `size` разных [[AbilitySpec]] в порядке выбора, без повторов. Подходящих меньше — вариантов меньше, может быть ни одного.

## Правила

- Кандидат — способность, которая общая (`Weapon == null`) или привязана к одному из надетых типов, и которую ещё можно взять (`run.CanTake`).
- Выборка взвешенная, без возвращения: каждая следующая выпадает с вероятностью, пропорциональной весу среди ещё не выбранных.
- Одинаковые набор, состояние захода и зерно дают одинаковый результат.

Подробно по шагам: [[Выбор способности]].
