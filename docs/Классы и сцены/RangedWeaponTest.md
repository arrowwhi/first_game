---
tags: [класс, сцена]
---

# RangedWeaponTest

Тестовая сцена лука: герой с [[RangedWeapon]] в слоте 1 и мечом в слоте 2, мишени, стена, скелеты, отладочная панель. Класс `Game.DevTools.RangedWeaponTest` наследует `Node3D`. В игру не входит.

- Скрипт: `features/dev_tools/RangedWeaponTest.cs`
- Сцена: `features/dev_tools/ranged_weapon_test.tscn`

Лежит в `dev_tools/`, а не в `weapons/ranged/`: собирает героя (`player/`) и скелетов (`enemies/`), а `weapons/` о них знать не может (порядок фич в `CLAUDE.md`). `dev_tools/` стоит правее всех фич и может использовать любую.

Запуск:

```bash
godot-mono --path . features/dev_tools/ranged_weapon_test.tscn
```

## Управление

| Ввод | Что делает |
|---|---|
| ЛКМ | выстрел; удержание — серия выстрелов с темпом лука |
| X | сменить лук на меч и обратно ([[Слоты оружия]]) |
| WASD | бег |
| курсор | прицел: герой поворачивается к курсору, кроме натяжения |
| R | по скелету в каждую точку появления (отладочная клавиша сцены, не действие ввода) |
| F3 или `` ` `` | [[DebugPanel]]: менять Ловкость и смотреть урон последнего попадания |

## Что в ней есть

| Узел | Где | Зачем |
|---|---|---|
| `WorldEnvironment`, `Sun` | — | небо, свет |
| `NavigationRegion3D` | — | сетка навигации для скелетов, запекается в `_Ready` (как в [[EnemySandbox]]); внутри пол и стена |
| `NavigationRegion3D/Floor` | (0; 0; 0) | пол 50 × 50 м, слой 1 |
| `NavigationRegion3D/Wall` | (4; 1,25; 0) | стена 0,4 × 2,5 × 4 м, слой 1: грань со стороны героя на x = 3,8 |
| `Hero` | (0; 0; 0) | экземпляр `hero.tscn` без правок; оружие в слоты кладёт скрипт сцены |
| `TargetA` | (0; 0; −8) | мишень `MeleeTestTarget` (здоровье 1000, броня 5) с надписью «A» |
| `TargetB` | (7; 0; 0) | такая же мишень за стеной, «B» |
| `TargetFar` | (0; 0; 20) | такая же мишень дальше дальности лука (18 м), «C» |
| `Projectiles` | — | `ProjectileParent` лука: сюда ложатся стрелы |
| `SpawnPoints/Spawn1`, `Spawn2` | (−10; 0; −14), (10; 0; −14) | точки появления скелетов |
| `FollowCamera` | — | [[FollowCamera]] за героем |
| `Hint` | — | подсказка по управлению |
| `DebugPanel` | — | [[DebugPanel]] с характеристиками и ударами героя |

Мишени устроены как в [[MeleeTest]]: `MeleeTestTarget` со своими `HealthComponent`, `StatsComponent` (`enemy_stat_rules`), `HurtboxComponent` на слое `enemy_hurtbox` и надписью здоровья.

## Настройки (`[Export]`)

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_hero` | `Hero` | герой |
| `_weapon1`, `_weapon2` | `bow.tres`, `sword.tres` | оружие слотов 1 и 2 |
| `_projectiles` | `Projectiles` | `Hero.ProjectileParent`: куда оружие героя кладёт стрелы |
| `_enemyScene` | `skeleton_minion.tscn` | сцена скелета |
| `_navigationRegion`, `_spawnPoints` | см. сцену | навигация и точки появления |
| `_spawnOnReady` | `true` | ставить скелетов при запуске; проверки без окна выключают и ставят сами |

## Что делает скрипт

В `_Ready`: запекает сетку навигации, задаёт герою `ProjectileParent = Projectiles`, кладёт `_weapon1` и `_weapon2` в слоты (`Hero.SetWeaponInSlot`), берёт в руки слот 1 и, если `_spawnOnReady`, ставит скелетов. Скелеты получают цель «герой» (`Enemy.Setup(hero)`) и идут к нему. Клип атаки и модель в руке меняет сам герой по `WeaponDef`.

## Открытые члены (для проверок без окна)

| Член | Что делает |
|---|---|
| `Enemy SpawnSkeleton(Vector3 position)` | скелет в точке с целью «герой» |
| `void SpawnAtPoints()` | по скелету в каждую точку появления (клавиша R) |

## Связи

- Проверяет [[RangedWeapon]], [[RangedWeaponDef]], [[Снаряды]], [[Оружие героя]].
- Герой и враги: [[Hero]], [[Enemy]].
