---
tags: [модель]
---

# AbilityPool

Набор способностей, из которого строится предложение. Класс `Game.Core.Abilities.AbilityPool`, файл `core/Abilities/AbilityPool.cs`.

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
- Набор копируется при создании и потом не меняется.
- Порядок важен: [[AbilityOffer]] перебирает кандидатов в порядке набора, поэтому при том же зерне и том же порядке выборка повторяется.

## Что изменится

План на шаг 8: набор будет собираться из ресурса-списка `AbilityDef`, каждый элемент отдаст запись через `ToSpec()`.
