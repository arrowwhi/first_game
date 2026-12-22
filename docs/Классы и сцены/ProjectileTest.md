---
tags: [класс, сцена]
---

# ProjectileTest

Тестовая сцена снаряда: стрелок, три мишени, стена. Класс `Game.Weapons.ProjectileTest` наследует `Node3D`. В игру не входит.

- Скрипт: `features/weapons/ProjectileTest.cs`
- Сцена: `features/weapons/projectile_test.tscn`

Лежит в `weapons/` и не зависит ни от героя, ни от врагов: вместо них узлы с компонентами из `shared/components/`. Снаряды запускает сам скрипт сцены через `Projectile.Launch`, без оружия.

Запуск:

```bash
godot-mono --path . features/weapons/projectile_test.tscn
```

## Клавиши

| Клавиша | Выстрел |
|---|---|
| 1 | из точки выстрела в мишень A (−Z) |
| 2 | в стену (+X), за ней мишень C |
| 3 | мимо всего (−X), исчезает по дальности |
| 4 | «вражеский» снаряд (маска `HeroHurtbox`) из точки (0; 1,2; −10) в стрелка, сквозь мишени B и A |
| 5 | в мишень A через оружие стрелка `Shooter/TestWeapon` (`Weapon.SpawnProjectile`) |

Клавиши — отладочные клавиши тестовой сцены (`Key.Key1`…`Key.Key5`), а не действия ввода игры. В углу экрана — здоровье мишеней и стрелка.

## Что в ней есть

| Узел | Где | Зачем |
|---|---|---|
| `WorldEnvironment`, `Sun`, `Camera3D` | — | небо, свет, камера сверху-сбоку |
| `Floor` | (0; 0; 0) | пол 40 × 40 м, `StaticBody3D` на слое 1 |
| `Wall` | (5; 1,25; 0) | стена 0,4 × 2,5 × 4 м, `StaticBody3D` на слое 1; `Wall/AimPoint` — точка прицела клавиши 2 |
| `Shooter` | (0; 0; 0) | стрелок: капсула, `HealthComponent` (100), `StatsComponent` (правила героя, Ловкость 10 → `RangedPower` 0,2), `HurtboxComponent` на слое 4 (`hero_hurtbox`), `Muzzle` — точка выстрела на высоте 1,2 м внутри его зоны |
| `TargetA` | (0; 0; −6) | мишень: цилиндр 0,4 × 1,8 м, `HealthComponent` (1000), `StatsComponent` (`enemy_stat_rules`, броня 5), `HurtboxComponent` на слое 5 |
| `TargetB` | (0; 0; −6,8) | такая же мишень вплотную за A |
| `TargetC` | (7; 0; 0) | такая же мишень за стеной |
| `Shooter/TestWeapon` | в начале координат стрелка | `ProjectileTestWeapon` (см. ниже) с встроенным в сцену [[WeaponDef]]: тип 2, урон 15, дальность 15 м; `ProjectileParent` — корень сцены |
| `EnemyMuzzle` | (0; 1,2; −10) | откуда стреляет клавиша 4 |
| `Hud/Info` | — | надпись со здоровьем |

## Настройки (`[Export]`)

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_projectileScene` | `projectile.tscn` | сцена снаряда |
| `_damage`, `_speed`, `_range` | 15, 20 м/с, 15 м | числа выстрела |
| `_shooterAgility` | 10 | Ловкость стрелка |
| `_shooterRules`, `_targetRules` | `hero_stat_rules`, `enemy_stat_rules` | правила характеристик стрелка и мишеней |
| `_missDirection` | (−1; 0; 0) | направление клавиши 3 |
| ссылки на узлы | см. сцену | `_weapon`, `_muzzle`, `_shooterStats`, `_shooterHealth`, `_targetHealth`, `_targetStats`, `_aimTarget`, `_wallPoint`, `_enemyMuzzle`, `_info` |

## Открытые члены (для проверок без окна)

| Член | Что делает |
|---|---|
| `Projectile Fire(Vector3 position, Vector3 direction, float speed, float range, uint targetMask)` | Выстрел снарядом сцены с уроном `_damage`, типом `Ranged`, характеристиками стрелка и общим генератором крита. |
| `void SetCritSeed(int seed)` | Новый общий генератор крита с этим зерном. |
| `FireAtTarget()`, `FireAtWall()`, `FireMiss()`, `FireAtShooter()` | Выстрелы клавиш 1–4; возвращают снаряд. |
| `bool FireWithWeapon()` | Выстрел клавиши 5 через оружие стрелка. |

## ProjectileTestWeapon

Тестовое оружие сцены: `Game.Weapons.ProjectileTestWeapon : Weapon`, файл `features/weapons/ProjectileTestWeapon.cs`, своей сцены нет. Каждый `TryAttack(in WeaponAim aim)` — один снаряд по горизонтали в сторону `aim.AimPoint` через `SpawnProjectile`; задержки нет, `IsBusy` всегда `false`. Нужно, чтобы проверить путь «оружие → снаряд → `HitLanded` оружия» до появления лука. Настройки: `_projectileScene`, `_projectileSpeed` (20 м/с), `_muzzleHeight` (1,2 м). В игру не входит.

## Связи

- Проверяет [[Projectile]] и механизм [[Снаряды]].
- Компоненты: [[HealthComponent]], [[StatsComponent]], [[HurtboxComponent]].
