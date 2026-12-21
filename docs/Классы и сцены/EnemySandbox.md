---
tags: [класс, сцена]
---

# EnemySandbox

Тестовая сцена врагов. В игру не входит. Класс `Game.Enemies.EnemySandbox` наследует `Node3D`.

- Скрипт: `features/enemies/EnemySandbox.cs`
- Сцена: `features/enemies/enemy_sandbox.tscn`

Запуск:

```bash
godot-mono --path . features/enemies/enemy_sandbox.tscn
```

## Что на сцене

| Узел | Что | Где |
|---|---|---|
| `NavigationRegion3D` | сетка запекается при старте | — |
| `NavigationRegion3D/Floor` | пол 30 × 30 м, коробка толщиной 1 м, верх на 0 | (0, 0, 0) |
| `NavigationRegion3D/Wall` | стена 10 × 2 × 1 м между точками появления и мишенью | (0, 1, 0) |
| `Target` | мишень: `StaticBody3D` на слое 2 `hero`, синяя капсула 0,5 × 2,4 м, [[HealthComponent]] на 100 000, [[HurtboxComponent]] на слое 4 `hero_hurtbox` | (0, 0, 8) |
| `SpawnPoints/Spawn1…3` | точки появления (`Marker3D`) | (−3, 0, −9), (0, 0, −9), (3, 0, −9) |
| `Camera3D` | камера сверху под 53° с юга | (0, 20, 14) |
| `Sun`, `WorldEnvironment` | свет и небо, как в [[TestFloor]] | — |

Мишень стоит на слое `hero`, как тело героя: враги упираются в неё. Под `NavigationRegion3D` она не лежит, поэтому в сетку не попадает.

## Что делает скрипт

- В `_Ready` запекает сетку в главном потоке (`BakeNavigationMesh(onThread: false)`): она готова сразу, в том числе без окна, и не устаревает при правке сцены. Параметры сетки — как у [[Arena01]]: по коллайдерам слоя 1, агент высотой 2,5 м и радиусом 0,5 м.
- Создаёт по скелету из `skeleton_minion.tscn` в каждой точке появления и зовёт `Setup(Target)`.
- По `Enemy.Died` создаёт нового скелета в следующей точке по кругу, если включено `_respawnOnDeath`. Это проверка создания узлов изнутри обработчика сигнала физики.
- По ЛКМ (действие `attack`) пускает луч из камеры по слою `enemy_hurtbox` и бьёт попавшего врага на `_clickDamage` от позиции мишени: видны вспышка и отброс. Три щелчка убивают мелкого скелета.

## Настройки (`[Export]`)

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_enemyScene` | `skeleton_minion.tscn` | кого создавать |
| `_target` | `Target` | цель врагов |
| `_navigationRegion` | `NavigationRegion3D` | что запекать |
| `_spawnPoints` | `SpawnPoints` | дочерние `Node3D` — точки появления |
| `_respawnOnDeath` | да | создавать нового врага по `Died` |
| `_clickDamage` | 10 | урон за щелчок |

## Связи

- Проверяет [[Enemy]] и [[Поведение врага]].
