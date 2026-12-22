---
tags: [модель]
---

# HeroStatsMirror

Держит блок характеристик героя в заходе равным характеристикам профиля, не делая блок общим. Класс `Game.Core.Progression.HeroStatsMirror : IDisposable`, файл `core/Progression/HeroStatsMirror.cs`. Создаёт его связка [[HeroProfileBinder]]. Зачем отдельный блок: [[Герой на профиле]].

```csharp
public sealed class HeroStatsMirror : IDisposable
{
    public HeroStatsMirror(HeroProfile profile, StatBlock target);
    public HeroProfile Profile { get; }
    public StatBlock Target { get; }
    public void Sync();
    public void Dispose();
}
```

| Член | Смысл |
|---|---|
| конструктор | подписывается на `Equipment.SlotChanged`, `Equipment.ShieldActiveChanged`, `HeroLevel.PointsChanged` и `HeroProfile.ClassChanged` (шаг 13: база класса меняется и без очков) профиля и сразу вызывает `Sync`. `target` — сам `profile.Stats` → `ArgumentException` |
| `Sync()` | одной пакетной правкой (`StatBlock.Batch`): базы основных = `profile.Stats.GetBase`, модификаторы предметов `Equipment.ActiveItems()` повешены, модификаторы снятых и выключенных (щит без ближнего боя) сняты через `RemoveBySource(item)`. Модификаторы других источников не трогает. Повторный вызов без изменений событий не даёт |
| `Dispose()` | отписка и снятие модификаторов предметов с блока героя одной пакетной правкой; базы остаются. Повторный вызов ничего не делает |

- Модификаторы на героя кладутся те же объекты [[Modifier]], что висят на профиле: запись неизменяемая, делить её можно. Источник — экземпляр [[ItemInstance]].
- Профиль подписан на `PointsChanged` раньше (в своём конструкторе), поэтому к вызову `Sync` базы профиля уже новые.
- Итоги совпадают с профилем, если у блока героя те же правила производных и на нём нет модификаторов захода.
- `IDisposable` — договорённость .NET «освободи явно», ближе всего к деструктору C++, но вызывается вручную или через `using`.

## Тесты

`tests/Progression/HeroStatsMirrorTests.cs`: копия баз и предметов при создании, слежение за надеванием, снятием, раскладкой и сбросом очков, правило щита, модификаторы захода остаются только у героя, одна пакетная правка на событие, `Dispose`, ошибки аргументов; смена класса — базы нового класса на блоке героя (шаг 13).
