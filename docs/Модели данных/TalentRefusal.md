---
tags: [модель]
---

# TalentRefusal

Почему ранг таланта нельзя купить. Перечисление `Game.Core.Talents.TalentRefusal`, файл `core/Talents/TalentRefusal.cs`. Возвращают [[TalentLoadout]] и [[RunTalents]]; из нескольких причин — первая по порядку.

| Значение | Число | Когда |
|---|---|---|
| `None` | 0 | можно купить (или куплено) |
| `UnknownNode` | 1 | узла нет в дереве |
| `BranchNotChosen` | 2 | ветка на выбор, а выбора ещё не было |
| `OtherBranchChosen` | 3 | выбрана другая ветка группы |
| `MaxRank` | 4 | взяты все ранги |
| `RootRequired` | 5 | не взят корень ветки |
| `MiddleRequired` | 6 | ключевой узел: не взят ни один узел второго яруса |
| `BranchPointsRequired` | 7 | ключевой узел: в ветке мало очков |
| `NotEnoughPoints` | 8 | не хватает свободных очков |

Как работает: [[Дерево талантов]].
