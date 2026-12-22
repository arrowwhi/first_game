---
tags: [класс]
---

# MeleeAttackState

Ближний удар. `Game.Enemies.MeleeAttackState : EnemyAttackState` ([[EnemyAttackState]]), `[GlobalClass]`, файл `features/enemies/state_machine/MeleeAttackState.cs`. Узел `StateMachine/MeleeAttack` в `enemy.tscn`.

- Замах и восстановление — как у шаблона: клип атаки, доворот к цели.
- Начало активной фазы: `Hitbox.Activate()`, конец (в том числе прерванной): `Hitbox.Deactivate()`.
- `Hitbox` — защищённое виртуальное свойство, по умолчанию зона врага `Enemy.Hitbox` ([[HitboxComponent]] с уроном `EnemyDef.AttackDamage`). Наследник с другой зоной (удар босса) переопределяет его.

| Поле | В `enemy.tscn` | Смысл |
|---|---|---|
| `_next` | `Chase` | куда после восстановления |
| `_animation` | пусто | клип; пусто — `Enemy.AttackAnimation` |

Тайминги мелкого скелета: [[Поведение врага]], раздел «Удар».

Связи: [[EnemyStateMachine]], [[Урон через зоны]].
