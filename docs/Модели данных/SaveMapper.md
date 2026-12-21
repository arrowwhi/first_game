---
tags: [модель]
---

# SaveMapper

Перевод [[HeroProfile]] в [[SaveData]] и обратно. Статический класс `Game.Core.Save.SaveMapper`, файл `core/Save/SaveMapper.cs`.

```csharp
public static class SaveMapper
{
    public static SaveData Capture(HeroProfile profile);
    public static SaveResult<HeroProfile> Restore(SaveData data, ProfileRules rules, IItemCatalog catalog);
}
```

## Capture

Снимок профиля. Порядок записей устойчивый: разложенные очки и места экипировки по числу перечисления, ступени по Id уровня. Одинаковый профиль даёт одинаковый JSON. Пустые места не пишутся.

## Restore

Собирает новый профиль по правилам ([[ProfileRules]]) и справочнику данных ([[IItemCatalog]]). Результат — [[SaveResult]]: профиль и список предупреждений ([[SaveWarning]]) или ошибка ([[SaveError]]).

Как обрабатываются неполные и устаревшие данные: [[Сохранение профиля]].

> [!note] Известное ограничение
> При плоской стоимости уровня (`CostPerLevel = 0`, маленький `BaseCost`) и огромном опыте петля повышения в `HeroLevel.FromState` идёт по одному уровню за шаг и может работать долго.

## Тесты

`tests/Save/SaveMapperTests.cs`: круговой проход профиль → данные → JSON → данные → профиль для полного и для нового профиля, щит при оружии ближнего боя, устаревшие база и бонус, неверные предметы и бонусы, проблемы мест экипировки, полный рюкзак, лишний опыт, ступень выше предела, неизвестные характеристики, повреждённые значения героя.
