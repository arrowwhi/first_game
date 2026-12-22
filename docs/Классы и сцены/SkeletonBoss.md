---
tags: [сцена]
---

# SkeletonBoss

Босс десятой волны — «Король-некромант» (`DESIGN.md`, раздел 7): крупный скелет с клинком и большим щитом, три приёма с подсказкой (рывок, серия кругов, призыв мелких скелетов) и обычный удар клинком вплотную. Сцена `features/enemies/boss/skeleton_boss.tscn`, корень `SkeletonBoss` — [[Enemy]], наследник `enemy.tscn`. Числа — `data/enemies/skeleton_boss.tres` ([[BossDef]]). Как приёмы выглядят в бою: [[Приёмы босса]].

В волны и заход босс ещё не включён: полоску здоровья и исполнение призыва делает сборка шага ([[Контракт врагов]], «Босс: что нужно от сборки»). Проверяется в тестовой сцене [[BossTest]].

## Что переопределено

| Что | Значение |
|---|---|
| `_def` | `data/enemies/skeleton_boss.tres` ([[BossDef]]) |
| `_attackAnimation` | `1H_Melee_Attack_Chop` (удар клинком) |
| `Model` | `Skeleton_Mage.glb`, масштаб 1,7 (вместе с поворотом на 180°). Корень не масштабируется. В руках: `BladeSlot` (`BoneAttachment3D` на `handslot.r`) — `Skeleton_Blade.gltf`, `ShieldSlot` (`handslot.l`) — `Skeleton_Shield_Large_A.gltf`. `[editable path="Model"]` |
| капсула тела | радиус 0,75 м, высота 3,7 м, центр 1,85 м |
| капсула зоны получения урона | радиус 0,8 м, высота 3,7 м |
| `NavigationAgent3D` | радиус 0,75 м, высота 3,7 м |
| `HitboxComponent` | коробка 2,6 × 2,2 × 2,2 м, центр 1,7 м впереди на высоте 1,5 м |
| `DashHitbox` (новый) | зона рывка, как у [[EliteWarrior]]: коробка 2,2 × 2,2 × 1,6 м, центр 1,2 м впереди на высоте 1,5 м, маска 4 `hero_hurtbox` |
| `DashTelegraph` (новый) | полоса рывка на полу шириной 2,2 м, красно-оранжевая, `top_level`, скрыта |
| `SummonTelegraph` (новый) | круг призыва: `CylinderMesh` радиусом 1 м и высотой 0,02 м, голубой полупрозрачный без освещения, `top_level`, скрыт. Растягивает [[BossSummonState]] |
| `StateMachine._hitStunState` | пусто: оглушения нет |
| `StateMachine/BossChase` (новый) | [[BossChaseState]]: `_attack` → `MeleeAttack`, `_summon` → `Summon`, `_dash` → `Dash`, `_areaAttack` → `AreaAttack` |
| `StateMachine/Dash` (новый) | [[DashState]] из `elite/` без правок: `_next` → `BossChase`, `_hitbox` → `DashHitbox`, `_telegraph` → `DashTelegraph` |
| `StateMachine/AreaAttack` (новый) | [[BossAreaAttackState]]: `_next` → `BossChase`, `_animation` = `Spellcast_Raise` |
| `StateMachine/Summon` (новый) | [[BossSummonState]]: `_next` → `BossChase`, `_telegraph` → `SummonTelegraph` |
| `Idle._next`, `MeleeAttack._next`, `HitStun._next` | → `BossChase` |

Круги удара по площади — своя наследуемая сцена `features/enemies/boss/boss_area_strike.tscn` от `area_strike.tscn` ([[AreaStrike]]): зелёный `material_override` у `Warning`, `WarningFill` и `Flash`, чтобы отличать от фиолетовых кругов мага.

Модель мага выбрана потому, что у мага есть клипы каста и призыва (`Spellcast_Raise`, `Spellcast_Summon`), а при масштабе 1,7 со шляпой он вдвое выше героя и заметно крупнее элиты (воин × 1,3 с топором). Зацикливание `Idle` и `Running_A` уже задано в `.import` модели мага, `.import` не правился.

Чтобы босса не путали с магом, он перекрашен своими материалами (модель не правится, переопределение `surface_material_override/0` на мешах внутри `Model`):

| Материал | На каких мешах | Что |
|---|---|---|
| `assets/own/materials/boss_skeleton.tres` | `Skeleton_Mage_Hat`, `Skeleton_Mage_Body`, `Skeleton_Mage_ArmLeft`, `Skeleton_Mage_ArmRight` | та же текстура модели, умноженная на тёмный фиолетово-серый, слабое фиолетовое свечение: шляпа и мантия почти чёрные вместо бордовых |
| `assets/own/materials/boss_eyes.tres` | `Skeleton_Mage_Eyes` | ярко-зелёные светящиеся глаза без освещения (у мага жёлтые) |

Череп, челюсть и ноги остаются с материалом модели, чтобы босс читался как скелет. Вспышка попадания ([[Enemy]]) идёт через `MaterialOverlay` и с этими материалами не конфликтует.

Сетка арены рассчитана на агента радиусом 0,5 м ([[Arena01]]), а у босса 0,75 м: в узком месте он может задевать стены. В [[BossTest]] сетка запечена под радиус босса.

## Поведение

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> BossChase: цель жива, карта готова
    BossChase --> Summon: призыв готов
    BossChase --> Dash: рывок готов, цель в 4,5–11 м, нет стены
    BossChase --> AreaAttack: каст готов, цель в 14 м
    BossChase --> MeleeAttack: цель ближе 2,6 м, удар готов
    Summon --> BossChase
    Dash --> BossChase
    AreaAttack --> BossChase
    MeleeAttack --> BossChase
    BossChase --> Idle: цели нет
```

Из любого состояния: смерть — `Dead`, пропажа цели — `Idle` ([[Конечный автомат врага]]). Попадание ни одно состояние не сбивает: оглушения нет. Порядок выбора и паузы между приёмами — [[BossChaseState]].

## Числа

| Что | Значение |
|---|---|
| здоровье | 1400 (Выносливость 138); у элиты 400 |
| броня | 10 (у остальных врагов 5) |
| скорость бега | 3,6 м/с, поворот 300°/с |
| обычный удар | дальность 2,6 м, урон 30, замах / окно / пауза 0,6 / 0,25 / 1,4 с |
| рывок | подготовка 0,8 с, 15 м/с, окно 4,5–11 м, урон 35, пауза 1,4 с, перезарядка 7 с |
| серия кругов | каст 0,9 с, 3 круга (во второй фазе 5) через 0,45 с, радиус 2,2 м, задержка 1,1 с, урон 25, дальность 14 м, стойка после серии 1,2 с, каст не чаще раза в 7 с |
| призыв | 3 мелких скелета на кольце 3 м, подготовка 1,5 с, пауза 0,8 с, первый через 5 с, дальше раз в 14 с (во второй фазе 8 с) |
| пауза между приёмами | 1 с |
| вторая фаза | здоровье не больше 50 % |
| `IsBoss`, `DisplayName` | да, «Король-некромант» |

Правила характеристик лежат подресурсом в `skeleton_boss.tres` (копия правил элиты: `MoveSpeed` 3,6, `Armor` 10), как у воина и элиты. Числа черновые, баланс — шаг 11.

Связи: [[BossDef]], [[Приёмы босса]], [[BossTest]], [[Контракт врагов]].
