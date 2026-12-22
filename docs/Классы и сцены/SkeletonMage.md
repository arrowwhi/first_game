---
tags: [сцена]
---

# SkeletonMage

Скелет-маг: держится на расстоянии и бьёт по площади, место удара заранее подсвечено кругом на полу. Замысел — `DESIGN.md`, раздел 7 («заставляет двигаться»). Своего скрипта корня нет: сцена наследует `enemy.tscn` и работает на [[Enemy]] (правило имён 1 в `CLAUDE.md`, исключение для наследуемой сцены без своего поведения). Своё поведение — состояние [[AreaAttackState]].

- Сцена: `features/enemies/mage/skeleton_mage.tscn`, корень `SkeletonMage`
- Данные: `data/enemies/skeleton_mage.tres` ([[MageDef]])
- Сцена удара: `features/enemies/mage/mage_area_strike.tscn` (фиолетовый [[AreaStrike]])
- Тестовая сцена: [[MageTest]]

## Что переопределено в наследуемой сцене

| Что | Значение |
|---|---|
| `_def` | `data/enemies/skeleton_mage.tres` |
| `Model` | экземпляр `Skeleton_Mage.glb`, повёрнут на 180° вокруг Y ([[Модели KayKit]]); `_model` → `Model`, `_animationPlayer` → `Model/AnimationPlayer` |
| посох | `Model/Rig/Skeleton3D/StaffSlot` — `BoneAttachment3D` на кости `handslot.r`, в нём `Skeleton_Staff.gltf` из `kaykit_skeletons/props/`. В `Skeleton_Mage.glb` оружия нет, поэтому у `Model` включены Editable Children (`[editable path="Model"]`), как у героя |
| `_attackAnimation` | `Spellcast_Raise` (2,1 с): маг поднимает посох над головой, к концу замаха (0,8 с) посох наверху |
| капсулы тела и зоны урона | радиус 0,45 / 0,5 м, высота 2,2 м, центр на 1,1 м (как у мелкого скелета) |
| `NavigationAgent3D` | радиус 0,45, высота 2,2 |
| `StateMachine/Chase` | `_attack` → `../AreaAttack`, `_keepDistance` → `../KeepDistance` |
| `StateMachine/KeepDistance` | `_attack` → `../AreaAttack` |
| `StateMachine/AreaAttack` | новый узел [[AreaAttackState]], `_next` → `../KeepDistance` |

Остальные клипы — по умолчанию [[Enemy]]: `Idle`, `Running_A`, `Hit_A`, `Death_C_Skeletons`. `Idle` и `Running_A` зациклены в `Skeleton_Mage.glb.import`. Узел `MeleeAttack` остаётся в сцене, но в него никто не переходит.

```
SkeletonMage (Enemy.cs)
└─ StateMachine
   ├─ Idle          _next → Chase
   ├─ Chase         _attack → AreaAttack, _keepDistance → KeepDistance
   ├─ MeleeAttack   (не используется)
   ├─ KeepDistance  _chase → Chase, _attack → AreaAttack
   ├─ HitStun       _next → Chase
   ├─ Dead
   └─ AreaAttack    _next → KeepDistance
```

## Поведение

1. Погоня ([[ChaseState]]): маг идёт к герою со скоростью 3,5 м/с. Как только герой ближе `AttackRange` (9 м) и каст готов, — каст. Ближе `PreferredRange` (7 м) — в держание дистанции.
2. Каст ([[AreaAttackState]]): 0,8 с жеста `Spellcast_Raise` (маг доворачивается к герою), затем круг радиусом 2 м в точке, где герой стоит в этот момент. Через 1 с круг бьёт всех героев в радиусе на 15 урона и исчезает. Маг 2,5 с отдыхает и возвращается в `KeepDistance`.
3. Держание дистанции ([[KeepDistanceState]]): между 4 и 7,5 м маг стоит лицом к герою и кастует, когда готов; ближе `MinRange` (4 м) отходит по сетке; дальше 7,5 м — снова погоня.

Стоящий герой маг держит на дальности каста: из погони он кастует уже с 9 м, после каста возвращается в погоню и кастует снова с того же места. Каст идёт не чаще раза в 3,4 с (0,8 + 0,1 + 2,5), поэтому два круга одного мага не лежат на полу одновременно.

Попадание в замахе сбивает каст (оглушение 0,3 с, отброс 6 м/с), круг не ставится, отсчёт до следующего каста не тратится. Попадание после того, как круг поставлен, его не отменяет. Смерть мага поставленный круг тоже не отменяет: удар живёт в мире сам по себе.

## Числа

| Число | Значение | Откуда |
|---|---|---|
| здоровье | 20 (Выносливость 0) | правила в `skeleton_mage.tres` |
| броня | 5 | те же правила |
| скорость бега | 3,5 м/с (мелкий скелет 5, герой 6) | правила в `skeleton_mage.tres` |
| поворот | 540°/с | `TurnSpeed` |
| дальность каста | 9 м | `AttackRange` |
| держит | 7 м (погоня — дальше 7,5) | `PreferredRange` |
| отходит ближе | 4 м | `MinRange` |
| замах / активная / пауза | 0,8 / 0,1 / 2,5 с | `AttackWindup`, `AttackActiveTime`, `AttackCooldown` |
| урон | 15 (Интеллект 0: без усиления) | `AttackDamage` |
| радиус круга | 2 м | `AreaRadius` |
| задержка до удара | 1 с | `AreaDelay` |
| оглушение, отброс | 0,3 с, 6 м/с | `HitStunDuration`, `KnockbackSpeed` |

Меч героя (22,86 за удар) убивает мага с одного удара. Чтобы выйти из круга, герою нужно пробежать до 2,5 м (радиус круга плюс радиус его зоны получения урона 0,5 м) — около 0,4 с при 6 м/с из 1 с задержки.

> [!warning] Черновые решения
> - Все числа на глаз, баланс — шаг 11.
> - Скорость бега — характеристика `MoveSpeed`, а в общих правилах врагов (`enemy_stat_rules.tres`) она 5 м/с для всех. Поэтому у мага свои правила характеристик вложенным подресурсом в `skeleton_mage.tres`: копия правил врагов с базой `MoveSpeed` 3,5. Изменение `enemy_stat_rules.tres` до мага не дойдёт.
> - Каст через стену: линии видимости удар не проверяет, как и посох героя ([[AreaStrike]]).
> - Добычи нет: таблицы подключаются на шаге 9.

## Связи

- [[Enemy]], [[EnemyDef]], [[MageDef]], [[AreaAttackState]], [[KeepDistanceState]].
- Как добавлен: [[Контракт врагов]]. Удар: [[AreaStrike]]. Щит героя против круга: [[Блок щитом]].
