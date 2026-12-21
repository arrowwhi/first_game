---
tags: [модель]
---

# RunAbilities

Способности одного захода: сколько раз взята каждая и что стоит в слотах Q и E. Класс `Game.Core.Abilities.RunAbilities`, файл `core/Abilities/RunAbilities.cs`. Живёт только внутри захода, между заходами не сохраняется.

```csharp
public sealed class RunAbilities
{
    public int TimesTaken(string id);
    public bool CanTake(AbilitySpec spec);
    public AbilitySpec? GetSlot(ActiveSlot slot);
    public bool NeedsSlotChoice(AbilitySpec spec);
    public void Take(AbilitySpec spec, ActiveSlot? replace = null);

    public event Action<AbilitySpec, int>? Taken;
    public event Action<ActiveSlot, AbilitySpec?>? SlotChanged;
}
```

| Член | Смысл |
|---|---|
| `TimesTaken(id)` | сколько раз взята способность; не взятая — 0 |
| `CanTake(spec)` | взятий меньше `MaxTakes` из [[AbilitySpec]] |
| `GetSlot(slot)` | что стоит в слоте; `null` — пусто |
| `NeedsSlotChoice(spec)` | способность применяемая и оба слота заняты: интерфейсу надо спросить, какой заменить |
| `Take(spec, replace)` | взять способность, см. ниже |
| `Taken` | событие: способность и новое число её взятий |
| `SlotChanged` | событие: слот и что в нём теперь |

## Взятие

- Предел исчерпан (`CanTake` вернул `false`) — `InvalidOperationException`.
- **Пассивная**: счётчик +1. `replace` должен быть `null`, иначе `ArgumentException`.
- **Применяемая**: встаёт в первый свободный слот, сначала Q, потом E; `replace` при этом должен быть `null`. Если оба заняты, `replace` обязателен: способность встаёт в этот слот, прежняя уходит из него. Неверная комбинация — `ArgumentException` (неизвестный слот — `ArgumentOutOfRangeException`).
- При исключении состояние не меняется: все проверки идут до изменения.

**Принятое решение:** применяемая способность, вытесненная из слота, остаётся взятой — счётчик не уменьшается, поэтому до конца захода она больше не предлагается.

## События

Обычные `event Action<...>` сборки логики. Рассылаются после того, как взятие применено целиком: в обработчике и счётчик, и слоты уже новые. Порядок: сперва `Taken`, затем `SlotChanged`, если менялся слот. Пассивная способность `SlotChanged` не даёт.

## ActiveSlot

Перечисление `Game.Core.Abilities.ActiveSlot`, файл `core/Abilities/ActiveSlot.cs`. Числа явные.

| Имя | Число | Клавиша |
|---|---|---|
| `Q` | 1 | Q, занимается первым |
| `E` | 2 | E |

## Что изменится

План на шаг 8: объект будет принадлежать заходу (его создаёт `RunController`), экран выбора и HUD будут слушать его события.
