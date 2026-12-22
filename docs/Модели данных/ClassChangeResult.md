---
tags: [модель]
---

# ClassChangeResult

Итог смены класса `HeroProfile.TryChangeClass` ([[HeroProfile]]). Перечисление `Game.Core.Progression.ClassChangeResult`, файл `core/Progression/ClassChangeResult.cs`.

| Имя | Число | Смысл |
|---|---|---|
| `Changed` | 0 | класс сменён |
| `SameClass` | 1 | герой уже этого класса, ничего не изменилось |
| `UnknownClass` | 2 | класса нет в правилах ([[ProfileRules]]) |
| `BackpackFull` | 3 | в рюкзаке не хватает места для снимаемого оружия и щита; сколько нужно — `ClassChangeSpaceNeeded` |

При любом итоге, кроме `Changed`, профиль не меняется. Отказ лагерь показывает в строке состояния ([[CampScreen]]). Подробно: [[Классы героя]].
