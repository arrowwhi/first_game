---
tags: [модель]
---

# RunAbilities

Способности одного захода: сколько раз взята каждая и что стоит в слотах Q и E. Класс `Game.Core.Abilities.RunAbilities`, файл `core/Abilities/RunAbilities.cs`. Живёт только внутри захода, между заходами не сохраняется.

```csharp
public sealed class RunAbilities
{
    public bool HasFreeSlot { get; }
    public int TimesTaken(string id);
    public bool CanTake(AbilitySpec spec);
    public AbilitySpec? GetSlot(ActiveSlot slot);
    public ActiveSlot? SlotOf(string id);
    public void Take(AbilitySpec spec);

    public event Action<AbilitySpec, int>? Taken;
    public event Action<ActiveSlot, AbilitySpec>? SlotFilled;
}
```

| Член | Смысл |
|---|---|
| `HasFreeSlot` | есть ли свободный слот, то есть можно ли ещё взять применяемую |
| `TimesTaken(id)` | сколько раз взята способность; не взятая — 0 |
| `CanTake(spec)` | можно ли взять сейчас, см. ниже |
| `GetSlot(slot)` | что стоит в слоте; `null` — пусто |
| `SlotOf(id)` | в каком слоте стоит применяемая с этим `Id`; `null` — ни в каком. `id == null` — `ArgumentNullException` |
| `Take(spec)` | взять способность, см. ниже |
| `Taken` | событие: способность и новое число её взятий |
| `SlotFilled` | событие: слот и вставшая в него применяемая |

## Когда способность можно взять

`CanTake(spec)` возвращает `true`, только если выполнено всё:

- взятий меньше `MaxTakes` из [[AbilitySpec]];
- у **применяемой** есть свободный слот. Применяемых за заход ровно две, по одной на Q и E: третью взять нельзя, заменить взятую тоже нельзя;
- у **усиления** его применяемая (`Upgrades`) уже взята.

Это одно правило: им же пользуется [[AbilityOffer]], отбирая кандидатов.

## Взятие

- `null` — `ArgumentNullException`.
- `CanTake` вернул `false` — `InvalidOperationException`; текст называет причину: предел исчерпан, свободного слота нет или применяемая для усиления не взята.
- **Пассивная** и **усиление**: счётчик +1, слоты не меняются.
- **Применяемая**: счётчик +1 и способность встаёт в первый свободный слот, сначала Q, потом E. Слот только заполняется, очищать его нечем.
- При исключении состояние не меняется и события не рассылаются: все проверки идут до изменения.

## События

Обычные `event Action<...>` сборки логики. Рассылаются после того, как взятие применено целиком: в обработчике и счётчик, и слоты уже новые. Порядок: сперва `Taken`, затем `SlotFilled`, если взята применяемая. Пассивная способность и усиление `SlotFilled` не дают.

## ActiveSlot

Перечисление `Game.Core.Abilities.ActiveSlot`, файл `core/Abilities/ActiveSlot.cs`. Числа явные.

| Имя | Число | Клавиша |
|---|---|---|
| `Q` | 1 | Q, занимается первым |
| `E` | 2 | E |

## Кто владеет

В игре объект создаёт и держит [[RunAbilitiesController]] — узел захода (`run.tscn`): один объект на заход, новый заход — новый объект. Экраны и HUD его событий не слушают: им хватает сигналов контроллера (`AbilityTaken`, `ActiveSlotFilled`) и [[RunController]].
