---
tags: [сцена]
---

# EliteWarrior

Усиленный воин: крупный воин с большим запасом здоровья и рывком на героя, «первая проверка сборки» на волне 5 (`DESIGN.md`, раздел 7). Сцена `features/enemies/elite/elite_warrior.tscn`, корень `EliteWarrior` — [[Enemy]]. Наследует сцену воина [[SkeletonWarrior]]: модель, топор, клипы и отсутствие оглушения берутся оттуда. Числа — `data/enemies/elite_warrior.tres` ([[EliteWarriorDef]]).

## Что переопределено

| Что | Значение |
|---|---|
| `_def` | `data/enemies/elite_warrior.tres` ([[EliteWarriorDef]]) |
| `Model` | масштаб 1,3 (вместе с поворотом на 180°). Корень `CharacterBody3D` не масштабируется: физика Godot этого не любит |
| капсула тела | радиус 0,65 м, высота 3,1 м, центр 1,55 м |
| капсула зоны получения урона | радиус 0,7 м, высота 3,1 м |
| `NavigationAgent3D` | радиус 0,65 м, высота 3,1 м |
| `HitboxComponent` | коробка 2,3 × 1,8 × 1,8 м, центр 1,4 м впереди на высоте 1,3 м |
| `DashHitbox` (новый) | [[HitboxComponent]] рывка: коробка 1,8 × 1,8 × 1,4 м, центр 1 м впереди на высоте 1,3 м; маска 4 `hero_hurtbox`, `CombatRules`, `AttackerStats`, `_origin` — как у обычной зоны. `Damage` пишет [[DashState]] из `DashDamage` |
| `DashTelegraph` (новый) | `MeshInstance3D` с `top_level`: полоса на полу шириной 1,8 м и длиной 1 м по Z, полупрозрачный красно-оранжевый материал без освещения (подресурс сцены), без тени, скрыт по умолчанию |
| `StateMachine/DashChase` (новый) | [[DashChaseState]]: `_attack` → `MeleeAttack`, `_dash` → `Dash` |
| `StateMachine/Dash` (новый) | [[DashState]]: `_next` → `DashChase`, `_hitbox` → `DashHitbox`, `_telegraph` → `DashTelegraph` |
| `Idle._next`, `MeleeAttack._next`, `HitStun._next` | → `DashChase` (перепривязка; узел `Chase` базы остаётся, но в него никто не переходит) |

Размеры капсул и зон умножены на 1,3 вслед за моделью. Сетка арены с шага 7 запечена под агента 0,75 м ([[Arena01]], [[Навигация крупных врагов]]): элита радиусом 0,65 м в неё укладывается.

## Поведение

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> DashChase: цель жива, карта готова
    DashChase --> Dash: рывок готов, цель в 4–9 м, между ними нет стены
    DashChase --> MeleeAttack: цель ближе AttackRange, удар готов
    Dash --> DashChase: пауза после броска кончилась
    MeleeAttack --> DashChase: восстановление кончилось
    DashChase --> Idle: цели нет
    Dash --> Idle: цели нет (рывок обрывается)
    MeleeAttack --> Idle: цели нет
```

Смерть из любого состояния — `Dead`, как у всех ([[Конечный автомат врага]]). Оглушения нет (наследие воина), а сам рывок попаданием не сбивается в любом случае. Как устроен рывок: [[Рывок врага]].

## Числа

| Что | Значение |
|---|---|
| здоровье | 400 (Выносливость 38), у воина 140, у мелкого 40 |
| скорость бега | 3,8 м/с: клип `Running_B` при масштабе 1,3 даёт шаг ≈ 3,9 м/с |
| поворот | 360°/с |
| обычный удар | дальность 2,3 м, урон 25, замах / окно / пауза 0,75 / 0,25 / 1,4 с |
| рывок | подготовка 0,9 с, скорость 14 м/с, окно дистанций 4–9 м, урон 30, пауза 1,2 с, перезарядка 5 с |
| `IsBoss` | нет; `DisplayName` = «Усиленный воин» |
| `IsElite` | да: полоска здоровья над головой крупнее и в золотистой рамке ([[EnemyHealthBars]]) |

Правила характеристик — общие `data/stats/enemy_stat_rules.tres`, скорость бега 3,8 м/с — поле `MoveSpeed` в `elite_warrior.tres` ([[EnemyDef]]). Числа черновые, баланс — шаг 11. В заходе элита появляется на волнах 5 и 9 ([[Волны первого уровня]]).

## Тестовая сцена

`features/enemies/elite/elite_sandbox.tscn` (корень `EliteSandbox`) — наследник [[EnemySandbox]] с `_enemyScene` = `elite_warrior.tscn`: три элиты обходят стену и рвутся к мишени. В игру не входит.

```bash
godot-mono --path . features/enemies/elite/elite_sandbox.tscn
```

Связи: [[Контракт врагов]], [[EliteWarriorDef]], [[IDashDef]].
