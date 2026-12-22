---
tags: [класс]
---

# AreaAttackState

Удар по площади врага: жест каста, затем круг-предупреждение [[AreaStrike]] в точке цели и через задержку удар. `Game.Enemies.AreaAttackState : EnemyAttackState` ([[EnemyAttackState]]), `[GlobalClass]`, файл `features/enemies/state_machine/AreaAttackState.cs`. Узел `StateMachine/AreaAttack` в [[SkeletonMage]].

## Откуда числа

Состояние берёт числа не из конкретного ресурса, а через интерфейс [[IAreaAttackDef]]: в `OnSetup` приводит `Enemy.Def` к нему. Так то же состояние встанет в сцену любого врага, чей наследник [[EnemyDef]] реализует интерфейс (босс), без правок кода.

| Член `EnemyAttackState` | Переопределён на |
|---|---|
| `Range` | `AreaRange` |
| `WindupTime` | `AreaWindup` |
| `ActiveTime` | `AreaActiveTime` |
| `CooldownTime` | `AreaCooldown` |

Ресурс не реализует интерфейс или в нём нет `AreaScene` — ошибка в журнале при настройке, `CanStart` всегда `false`: враг с таким состоянием просто не кастует.

## Фазы

- **Замах** (`AreaWindup`): клип атаки врага (`_animation` или `Enemy.AttackAnimation`; у мага `Spellcast_Raise`), враг доворачивается к цели. Круга ещё нет.
- **Начало активной фазы** (`OnActiveStarted`): если цель жива, сцена `AreaScene` создаётся, кладётся в мир (`Enemy.AddToWorld`) и запускается (`Launch`):

| Поле `AreaStrikeLaunch` | Значение |
|---|---|
| `Position` | позиция цели в этот момент, `Y = 0` (пол) |
| `Radius`, `Delay` | `AreaRadius`, `AreaDelay` |
| `Damage` | `AreaDamage` |
| `WeaponType` | `Magic`: урон усиливает Интеллект врага |
| `TargetHurtboxMask` | `Layers.HeroHurtbox`: только зоны героя, другие враги урона не получают |
| `AttackerStats` | `Enemy.Stats` |

- **Активная фаза и восстановление**: состояние ничего не делает, удар идёт сам. Потом `_next`.

Задержка удара от скорости атаки врага не зависит (её считает `AreaStrike`), а фазы атаки — делятся на неё, как у любой [[EnemyAttackState]].

## Прерывания

| Событие | Что с ударом |
|---|---|
| попадание или смерть в замахе | круг не ставится; отсчёт до следующей атаки не тратится (так устроена [[EnemyAttackState]]) |
| смерть или удаление цели в замахе | машина сразу в `Idle`, круг не ставится |
| что угодно после постановки круга | круг остаётся и бьёт: `AreaStrike` отменить нельзя, он живёт в мире, а не во враге |

На сигналы удара (`AreaStrike.Hit`, `Struck`) состояние не подписано. Если понадобится — только через `Connect(...)`, а не `+=`: удар переживает врага (`CLAUDE.md`, «Проверено на шаге 5»).

## Открытые члены (для проверок)

| Член | Что |
|---|---|
| `int StrikesPlaced` | сколько кругов поставило состояние |
| `AreaStrike? LastStrike` | последний круг, `null` после его удаления |

## Связи

- [[EnemyAttackState]], [[IAreaAttackDef]], [[MageDef]], [[AreaStrike]].
- Где стоит: [[SkeletonMage]]; у босса — наследник с серией кругов [[BossAreaAttackState]]. Как переиспользовать в боссе: [[Контракт врагов]], «Удар по площади с подсветкой».
