---
tags: [класс, сцена]
---

# Projectile

Общий снаряд: стрела лука и скелета-стрелка, снаряды магии. Класс `Game.Weapons.Projectile` наследует `Node3D`.

- Скрипт: `features/weapons/projectiles/Projectile.cs`
- Параметры запуска: `features/weapons/projectiles/ProjectileLaunch.cs` (`readonly record struct ProjectileLaunch`)
- Сцена: `features/weapons/projectiles/projectile.tscn`

Летит прямо (или как велит наследник), бьёт одну цель дочерней зоной атаки и исчезает о стену, по дальности или по времени жизни. О том, кто стрелял, не знает: кого бить, задаёт маска целей. Поэтому один и тот же снаряд годится и герою, и врагам. Как работает полёт: [[Снаряды]].

Корень — `Node3D`, а не `Area3D`: снаряд двигается сам, а бьёт обычным [[HitboxComponent]], как меч. Зона атаки не дублируется, а путь урона тот же: [[Урон через зоны]].

## Узлы сцены

| Узел | Тип | Зачем |
|---|---|---|
| `Projectile` | `Node3D` | корень, скрипт снаряда; перед — локальная −Z |
| `HitboxComponent` | [[HitboxComponent]] | зона атаки: слоя нет, маска 16 (перезаписывается в `Launch`), `WeaponType = Ranged` (2), `CombatRules` = `data/stats/combat_rules.tres`, `MaxTargets = 1` |
| `HitboxComponent/CollisionShape3D` | сфера радиусом 0,15 м | в начале координат снаряда |
| `Model` | `arrow.gltf` из `kaykit_adventurers/props/` | стрела 0,75 м; в модели остриё смотрит в −Y, узел повёрнут на +90° вокруг X, чтобы остриё смотрело в −Z |

## Настройки (`[Export]`)

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_hitbox` | узел `HitboxComponent` | зона атаки |
| `_maxLifetime` | 10 с | страховка: через столько секунд полёта снаряд исчезает, даже если дальность не пройдена |

## Запуск

Снаряд создают из сцены, добавляют в дерево и один раз зовут `Launch`. Обычно это делает `Weapon.SpawnProjectile` ([[Weapon]]): он же кладёт снаряд в `ProjectileParent` оружия и пересылает попадания в `HitLanded` оружия.

`Launch(ProjectileLaunch launch)` ставит снаряд в начальную точку, поворачивает по направлению, передаёт числа в зону атаки и включает её (`Activate`). До `Launch` `_PhysicsProcess` выключен. `Launch` до добавления в дерево, повторный `Launch` и нулевое направление — ошибка в журнал (при нулевом направлении снаряд удаляется).

Поля `ProjectileLaunch` (заполняются инициализатором `new ProjectileLaunch { ... }`; помеченные «да» обязательны — без них не компилируется):

| Поле | Обязательно | Смысл |
|---|---|---|
| `Position` | да | начальная позиция в мире |
| `Direction` | да | направление; длина любая, снаряд нормирует |
| `Speed` | да | скорость, м/с |
| `MaxRange` | да | наибольший путь, м (обычно `WeaponDef.Range`) |
| `Damage` | да | урон оружия до формулы |
| `WeaponType` | нет | [[WeaponType]]: какая характеристика атакующего усиливает урон; пусто — остаётся тип из сцены снаряда (`Ranged`) |
| `TargetHurtboxMask` | да | маска зон получения урона: `Layers.EnemyHurtbox` у героя, `Layers.HeroHurtbox` у врагов |
| `AttackerStats` | нет | [[StatsComponent]] атакующего; пусто — без усиления и крита |
| `CombatRules` | нет | [[CombatRulesDef]]; пусто — остаются правила из сцены |
| `CritRandom` | нет | генератор крита оружия; пусто — свой у зоны |

## Открытые члены

| Член | Что делает |
|---|---|
| `virtual void Launch(ProjectileLaunch launch)` | Запуск, см. выше. |
| `Vector3 Direction` | Направление полёта, длина 1. Пишет только сам снаряд и наследник (`protected set`). |
| `float Speed` | Скорость, м/с. Можно менять в полёте. |
| `float MaxRange` | Наибольший путь, м. |
| `float Traveled` | Пройденный путь по траектории, м. |
| `uint TargetHurtboxMask` | Маска целей. |
| `bool IsFinished` | Попал или исчез и ждёт удаления. |

## Для наследников (`protected`)

| Член | Что делает |
|---|---|
| `virtual Vector3 ComputeVelocity(float dt)` | Скорость на этот кадр. Базовый снаряд: `Direction × Speed`. Наводящийся поворачивает `Direction` к цели и возвращает новую скорость; направление после кадра снаряд берёт из неё. |
| `HitboxComponent Hitbox` | Зона атаки: поменять форму или числа (например, радиус взрыва). |

Наследник: [[HomingProjectile]] (сцена `magic/homing_projectile.tscn`, наследованная от `projectile.tscn`) переопределяет `ComputeVelocity`; числа наведения получает после `SpawnProjectile`.

## Сигналы

- `Hit(HurtboxComponent target, float damage, bool isCritical)` — урон нанесён; сразу после него снаряд удаляется.
- `Expired()` — снаряд исчез без попадания: о стену, по дальности или по времени жизни.
- `Absorbed(HurtboxComponent target, float absorbed)` — удар целиком поглотил щит цели (`HitAbsorbed` зоны атаки): урона нет, поэтому ни `Hit`, ни `Expired`. Сразу после него снаряд удаляется в точке попадания, о щит, а не пролетает сквозь цель. Ровно один из трёх сигналов приходит за жизнь снаряда.

## Связи

- Как летит и что останавливает: [[Снаряды]].
- Кто запускает: [[Weapon]] (`SpawnProjectile`), лук [[RangedWeapon]], выстрел скелета-стрелка [[RangedAttackState]] (через `Launch` напрямую, маска `HeroHurtbox`).
- Проверяется в [[ProjectileTest]] и [[RangedWeaponTest]].
- Слои: [[Слои физики]].
