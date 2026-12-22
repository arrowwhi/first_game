---
tags: [сцена]
---

# SkeletonArcher

Сцена скелета-стрелка: `features/enemies/archer/skeleton_archer.tscn`. Наследует `enemy.tscn`, своего скрипта корня нет — корень работает на [[Enemy]] (как у мелкого скелета). Данные — [[ArcherDef]] (`data/enemies/skeleton_archer.tres`). Что стрелок делает в бою: [[Поведение стрелка]]. Как сделан по контракту: [[Контракт врагов]].

## Что переопределено

- `_def` → `skeleton_archer.tres`; клипы: `_idleAnimation` = `2H_Melee_Idle` (стойка с оружием в двух руках), `_attackAnimation` = `2H_Ranged_Aiming` (прицеливание — это и есть замах). Бег `Running_A`, попадание `Hit_A`, смерть `Death_C_Skeletons` — по умолчанию.
- Капсулы тела (0,45 × 2,2 м) и зоны получения урона (0,5 × 2,2 м), `NavigationAgent3D` (0,45 × 2,2 м) — как у мелкого скелета: модели одного роста.
- `Model` — экземпляр `Skeleton_Rogue.glb`, повёрнут на 180° вокруг Y ([[Модели KayKit]]).

## Узлы, добавленные к модели

```
Model (Skeleton_Rogue.glb)
└─ Rig/Skeleton3D
   └─ RightHand (BoneAttachment3D, кость handslot.r)
      └─ Crossbow (Skeleton_Crossbow.gltf, поворот +90° вокруг Y и 12° вверх)
         └─ Muzzle (Marker3D, (0; 0,1; 1,1) — у острия арбалета)
```

Своего оружия у модели нет, арбалет из того же пака повешен на кость правой руки. Поворот подобран по позе `2H_Ranged_Aiming`: в прицеливании арбалет смотрит вперёд, а наклон 12° вверх не даёт ему уходить в пол в стойке и беге (на этих клипах кость руки опущена). Меши арбалета — тоже меши модели, вспышка попадания ([[Enemy]]) на них ложится.

## Автомат

```
StateMachine
├─ Idle            _next → Chase                                         (как в enemy.tscn)
├─ Chase           _attack → RangedAttack, _keepDistance → KeepDistance  (перепривязано)
├─ MeleeAttack     не используется                                       (узел базовой сцены)
├─ KeepDistance    скрипт заменён: ArcherKeepDistanceState               (перепривязано)
│                  _chase → Chase, _attack → RangedAttack,
│                  _reposition → Reposition, _shot → RangedAttack
├─ HitStun         _next → Chase                                         (как в enemy.tscn)
├─ Dead
├─ RangedAttack    RangedAttackState, _next → KeepDistance, _muzzle → дуло (новый)
└─ Reposition      ArcherRepositionState, _next → KeepDistance, _shot → RangedAttack (новый)
```

Классы: [[RangedAttackState]], [[ArcherKeepDistanceState]], [[ArcherRepositionState]]. Узел `KeepDistance` остался узлом базовой сцены, у него заменён только скрипт на наследника ([[KeepDistanceState]] → `ArcherKeepDistanceState`): поля базового класса, заданные в `enemy.tscn` (`_chase`, `_hysteresis`, `_stuckTime`), работают как раньше. Так же `homing_projectile.tscn` заменяет скрипт корня ([[HomingProjectile]]).

Таблицы добычи стрелку не подключены: это шаг 9.

## Как проверено

Скриптом `SceneTree` без окна (`--fixed-fps 60`) на [[ArcherTest]], 37 проверок, два прогона подряд без расхождений — см. [[Поведение стрелка]], раздел «Как проверено». Снимки из окна: арбалет в руках, в замахе он поднят на цель, стрела видна в полёте.

## Связи

- [[Enemy]] — корень; [[ArcherDef]] — числа; [[Конечный автомат врага]] — устройство автомата.
- [[Projectile]] — стрела.
