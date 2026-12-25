---
tags: [модель]
---

# TalentBranchSpec

Ветка дерева талантов: `Root` (ярус 1), `MiddleA` и `MiddleB` (ярус 2), `Keystone` (ярус 3). Класс `Game.Core.Talents.TalentBranchSpec`, файл `core/Talents/TalentBranchSpec.cs`. Собирается из [[TalentBranchDef]], лежит в [[TalentTreeSpec]].

- `Nodes` — те же четыре узла ([[TalentNodeSpec]]) списком по ярусам; `TotalCost` — сколько очков стоит ветка целиком.
- `ChoiceGroup` — группа выбора: из веток с одной группой активна одна выбранная. `null` — ветка доступна всегда.
- Узел не своего яруса, повтор Id и пустая группа — `ArgumentException`.

Как работает: [[Дерево талантов]].
