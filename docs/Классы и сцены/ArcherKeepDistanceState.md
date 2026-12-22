---
tags: [класс]
---

# ArcherKeepDistanceState

Держание дистанции стрелка с выходом на линию огня. `Game.Enemies.ArcherKeepDistanceState : KeepDistanceState` ([[KeepDistanceState]]), `[GlobalClass]`, файл `features/enemies/archer/ArcherKeepDistanceState.cs`. Стоит скриптом на узле `StateMachine/KeepDistance` в [[SkeletonArcher]] вместо общего.

- Вход: как у базы (клип стойки) и сброс своего счётчика.
- Кадр: сначала кадр базы — её переходы (цель далеко — погоня, выстрел возможен — выстрел) идут первыми, движение (отход или доворот) база уже задала. Если база осталась, считается, сколько секунд подряд цель закрыта стеной (`RangedAttackState.HasLineOfFire()`); набралось `_blockedTime` — переход в `_reposition`.

Почему наследник, а не новое состояние рядом: у общего держания дистанции нет выхода «цель не видно», а без него стрелок за колонной стоял бы вечно. Наследник сохраняет всё поведение базы (отход, зажатый стреляет вблизи) и добавляет один выход. Общий `KeepDistanceState.cs` не менялся.

| Поле | В `skeleton_archer.tscn` | Смысл |
|---|---|---|
| `_chase`, `_hysteresis`, `_stuckTime`, `_stuckProgress` | из `enemy.tscn` | поля базы, см. [[KeepDistanceState]] |
| `_attack` | `RangedAttack` | выстрел с места (поле базы, перепривязано) |
| `_reposition` | `Reposition` | куда, если цель закрыта |
| `_shot` | `RangedAttack` | по нему проверяется линия огня |
| `_blockedTime` | 0,3 с | сколько цель должна быть закрыта подряд: защита от дёрганья, когда цель на миг заходит за край колонны |

Связи: [[ArcherRepositionState]], [[RangedAttackState]], [[Поведение стрелка]].
