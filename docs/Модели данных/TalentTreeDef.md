---
tags: [модель, ресурс]
---

# TalentTreeDef

Дерево талантов класса в данных. Ресурс `Game.Shared.TalentTreeDef` (`[GlobalClass]`), файл `shared/talents/TalentTreeDef.cs`. Экземпляры — `data/talents/warrior_talents.tres`, `archer_talents.tres`, `mage_talents.tres`; ссылается на них [[HeroClassDef]] (`Talents`).

| Поле | Смысл |
|---|---|
| `Id` | имя файла |
| `Rules` | общие числа, [[TalentRulesDef]] |
| `Branches` | ветки в порядке показа, [[TalentBranchDef]] |
| `HasNodesWithoutEffect` (считается) | есть ли узлы без `Effect`: по нему экраны показывают пометку «пока не действуют в бою» |

`ToSpec(heroClass)` собирает [[TalentTreeSpec]]. Id класса приходит от класса, в самом дереве его нет: копия класса из админки ссылается на дерево исходного и работает с ним.

В админке данных своей вкладки у деревьев нет: в карточке класса дерево показано только для чтения (Id, правила, список веток), править его там нельзя.

Как работает: [[Дерево талантов]].
