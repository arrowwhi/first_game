---
tags: [модель, ресурс]
---

# TalentBranchDef

Ветка дерева талантов в данных. Ресурс `Game.Shared.TalentBranchDef`, файл `shared/talents/TalentBranchDef.cs`. Одиннадцать экземпляров в `data/talents/`:

| Класс | Ветки |
|---|---|
| воин | `warrior_blood` (Кровь), `warrior_rage` (Ярость), `warrior_sweep` (Размах) |
| лучник | `archer_marksmanship` (Меткость), `archer_ricochet` (Рикошет), `archer_hunt` (Охота) |
| маг, стихии (группа `element`) | `mage_fire` (Огонь), `mage_ice` (Лёд), `mage_lightning` (Молния) |
| маг, общие | `mage_sorcerer` (Чародей), `mage_overload` (Перегрузка) |

Поля: `Id` (имя файла; выбранную стихию по нему хранит сохранение), `DisplayName`, `ChoiceGroup` (пусто — доступна всегда), узлы `Root`, `MiddleA`, `MiddleB`, `Keystone` — подресурсы [[TalentNodeDef]]. `ToSpec()` собирает [[TalentBranchSpec]].

Как работает: [[Дерево талантов]].
