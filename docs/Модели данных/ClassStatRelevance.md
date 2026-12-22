---
tags: [модель, правило]
---

# ClassStatRelevance

Какие производные характеристики показывать игроку при классе героя (`DESIGN.md`, 6.6). Статический класс `Game.Core.Progression.ClassStatRelevance`, файл `core/Progression/ClassStatRelevance.cs`. Одно правило для всех мест лагеря, где игрок видит производные: список «Производные» и столбец «что дают основные» на [[StatsScreen]], панель характеристик на [[InventoryScreen]]. Отладочная панель ([[DebugPanel]]) его не зовёт: там полный список.

```csharp
public static class ClassStatRelevance
{
    public static IReadOnlyList<StatId> ClassBound { get; }   // ShieldDurability, BarrierCapacity
    public static bool IsShown(StatId stat, HeroClassSpec? heroClass);
    public static IReadOnlyList<StatId> ShownDerivedFrom(StatRules rules, StatId primary, HeroClassSpec? heroClass);
}
```

## Правило

| Характеристика | Кому видна |
|---|---|
| `ShieldDurability` («Прочность щита») | классу со слотом щита (`HeroClassSpec.HasShieldSlot`) или чей приём её читает |
| `BarrierCapacity` («Прочность барьера») | классу, чей приём на ПКМ её читает (`HeroClassSpec.MoveStats`) |
| основные и остальные производные | всем |
| всё | без класса (`null`: правила профиля без классов, `HeroClass.None`) |

В данных игры: воин — всё, кроме прочности барьера; лучник — без обеих прочностей; маг — всё, кроме прочности щита.

Решает класс как данные, а не его номер: новый класс со слотом щита или с барьером на ПКМ получает строки сам. `ClassBound` — производные, которые работают только у щита или у приёма; производная нового приёма, не добавленная сюда, видна всем классам (безопасная сторона).

`ShownDerivedFrom` — `StatRules.DerivedFrom(primary)` ([[StatRules]]) без ненужных классу, в том же порядке. Пусто — у основной нет связей либо все они классу не нужны; различить можно по `DerivedFrom`.

Урон ближнего боя, дальнего боя и магии правило не скрывает: все три видны всем классам.

## Как данные доходят до правила

```
data/classes/mage.tres ─ SecondaryMove ─▶ data/moves/barrier.tres (BarrierMoveDef)
HeroClassDef.ToSpec(): HasShieldSlot ─▶ HeroClassSpec.HasShieldSlot
                       SecondaryMove.UsedStats ─▶ HeroClassSpec.MoveStats   (BarrierMoveDef: [BarrierCapacity])
HeroProfile.ClassSpec = Rules.FindClass(Class) ─▶ ClassStatRelevance.IsShown(stat, spec)
```

- [[HeroMoveDef]]`.UsedStats` — виртуальное свойство типа ресурса, а не поле `.tres`: какую характеристику читает узел приёма, решает его код ([[Barrier]] читает `BarrierCapacity`). Поле в данных могло бы с кодом разойтись.
- Прочность щита идёт от слота щита, а не от приёма «блок щитом»: её даёт щит-предмет, а надеть его можно только в слот щита.
- [[HeroProfile]]`.ClassSpec` — запись текущего класса; у правил без классов `null`.

## Тесты

`tests/Progression/ClassStatRelevanceTests.cs`: воин, лучник, маг и профиль без класса — по каждому `StatId`; новый класс со щитом и барьером видит обе прочности; приём, читающий прочность щита, показывает её без слота щита; `ShownDerivedFrom` по классам и случай «все связи основной классу не нужны»; копия `MoveStats` без повторов и отказ на основной; `HeroProfile.ClassSpec`. В игре — сценарий `checks/camp/class_stats.gd` ([[Проверочные сценарии]]).

## Связи

- Механизм: [[Классы героя]], [[Подсказки новичку]].
- Данные: [[HeroClassSpec]], [[HeroClassDef]], [[HeroMoveDef]], [[BarrierMoveDef]], [[StatId]].
