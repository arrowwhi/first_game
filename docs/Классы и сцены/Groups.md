---
tags: [класс]
---

# Groups

Имена групп узлов. Статический класс `Game.Shared.Groups`, файл `shared/Groups.cs`.

Группа в Godot — метка на узле. По ней узлы находят друг друга без прямых ссылок: `AddToGroup`, `IsInGroup`, `GetTree().GetNodesInGroup(...)`.

## Что в нём

| Константа | Группа | Кто в ней |
|---|---|---|
| `Hero` | `hero` | герой |
| `Enemies` | `enemies` | все живые враги |

Поля типа `StringName`, поэтому `static readonly`, как в [[InputActions]].

Пока группы никто не выставляет: герой и враги добавятся в них в ветках шага 2.
