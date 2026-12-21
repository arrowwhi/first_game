---
tags: [модель]
---

# AbilityOffer

Предложения способностей: обычное после волны и выбор применяемой. Статический класс `Game.Core.Abilities.AbilityOffer`, файл `core/Abilities/AbilityOffer.cs`.

```csharp
public static class AbilityOffer
{
    public const int DefaultSize = 3;

    public static IReadOnlyList<AbilitySpec> RollRegular(
        AbilityPool pool,
        RunAbilities run,
        IEnumerable<WeaponType> equippedWeapons,
        Random rng,
        int size = DefaultSize);

    public static IReadOnlyList<AbilitySpec> RollActive(
        AbilityPool pool,
        RunAbilities run,
        IEnumerable<WeaponType> equippedWeapons,
        Random rng,
        int size = DefaultSize);
}
```

| Метод | Какие виды предлагает |
|---|---|
| `RollRegular` | пассивные и усиления; применяемых нет никогда |
| `RollActive` | только применяемые; когда оба слота заняты — пустой список |

Когда вызывать какой метод, класс не знает: моменты выбора — данные захода.

| Параметр | Смысл |
|---|---|
| `pool` | откуда выбирать, [[AbilityPool]] |
| `run` | что уже взято в заходе, [[RunAbilities]] |
| `equippedWeapons` | типы надетого оружия ([[WeaponType]]): от 0 до 2, могут совпадать |
| `rng` | генератор с зерном; другой случайности нет |
| `size` | сколько вариантов нужно; меньше нуля — `ArgumentOutOfRangeException` |

Результат — до `size` разных [[AbilitySpec]] в порядке выбора, без повторов. Подходящих меньше — вариантов меньше, может быть ни одного.

## Правила

- Кандидат — способность нужного вида, которая общая (`Weapon == null`) или привязана к одному из надетых типов, и которую сейчас можно взять (`run.CanTake`). Отбор по оружию одинаков для всех видов, у усиления тоже своё поле `Weapon`.
- Из `CanTake` следует: усиления предлагаются только для уже взятых применяемых, взятые до предела не предлагаются, применяемая — только если она ещё не взята и есть свободный слот.
- Выборка взвешенная, без возвращения: каждая следующая выпадает с вероятностью, пропорциональной весу среди ещё не выбранных. Алгоритм у обоих методов общий.
- Одинаковые набор, состояние захода и зерно дают одинаковый результат.

Подробно по шагам: [[Выбор способности]].
