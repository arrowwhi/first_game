---
tags: [модель]
---

# AbilityPool

Набор способностей, из которого строятся предложения. Класс `Game.Core.Abilities.AbilityPool`, файл `core/Abilities/AbilityPool.cs`.

```csharp
public sealed class AbilityPool
{
    public AbilityPool(IEnumerable<AbilitySpec> abilities);
    public IReadOnlyList<AbilitySpec> All { get; }
    public AbilitySpec Get(string id);
    public bool TryGet(string id, out AbilitySpec? spec);
}
```

| Член | Смысл |
|---|---|
| `All` | все [[AbilitySpec]] в исходном порядке |
| `Get(id)` | способность по `Id`; нет такой — `KeyNotFoundException` |
| `TryGet(id, out spec)` | то же без исключения: `false` и `null`, если нет |

## Правила

- Набор приходит как данные, папка не сканируется (`CLAUDE.md`, «Данные», правило 5).
- `Id` в наборе уникальны: дубль — `ArgumentException` в конструкторе. Пустой элемент — `ArgumentNullException`.
- Каждое усиление ссылается полем `Upgrades` на способность из этого же набора, и она применяемая. Нет такой или она пассивная или сама усиление — `ArgumentException`. Ссылки проверяются, когда собран весь набор, поэтому применяемая может стоять в списке и после своего усиления.
- Набор копируется при создании и потом не меняется.
- Порядок важен: [[AbilityOffer]] перебирает кандидатов в порядке набора, поэтому при том же зерне и том же порядке выборка повторяется.

## Откуда берётся

В игре набор собирает ресурс-список [[AbilityPoolDef]] (`ToPool()`): каждый [[AbilityDef]] отдаёт запись через `ToSpec()`.
