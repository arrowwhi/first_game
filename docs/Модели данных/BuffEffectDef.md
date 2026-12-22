---
tags: [модель, ресурс]
---

# BuffEffectDef

Одно изменение характеристики от усиления. Класс ресурса `Game.Items.BuffEffectDef : Resource`, файл `features/items/BuffEffectDef.cs`, помечен `[GlobalClass]`. Шаг 9. Живёт подресурсом внутри [[BuffDef]], своего файла и `Id` нет. В Core уходит записью `BuffEffect` (см. [[BuffSpec]]) через `ToSpec()`.

| Поле | Смысл |
|---|---|
| `Stat` | какая характеристика ([[StatId]]), в `.tres` числом |
| `Kind` | прибавка (1) или процент (2) ([[Modifier]]), в `.tres` числом |
| `Value` | значение; у процента — доля: 0,5 = +50% |

## Связи

- Входит в [[BuffDef]]. Механизм: [[Временные усиления]].
