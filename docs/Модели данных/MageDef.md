---
tags: [модель, ресурс]
---

# MageDef

Числа скелета-мага. Класс ресурса `Game.Enemies.MageDef : EnemyDef, IAreaAttackDef`, файл `features/enemies/mage/MageDef.cs`, `[GlobalClass]`. Экземпляр — `data/enemies/skeleton_mage.tres`, его получает [[SkeletonMage]] в поле `_def`.

К полям [[EnemyDef]] добавляет группу «Удар по площади»:

| Поле | Единицы | Смысл |
|---|---|---|
| `AreaScene` | сцена | сцена удара, корень — [[AreaStrike]]; у мага `features/enemies/mage/mage_area_strike.tscn` |
| `AreaRadius` | м | радиус круга |
| `AreaDelay` | с | сколько круг-предупреждение лежит до удара |

Остальные числа удара — общие поля атаки `EnemyDef`: других атак у мага нет. Через [[IAreaAttackDef]] они отдаются явной реализацией интерфейса (`float IAreaAttackDef.AreaRange => AttackRange;`), в инспекторе их второй раз не видно:

| `IAreaAttackDef` | Поле `EnemyDef` |
|---|---|
| `AreaRange` | `AttackRange` |
| `AreaWindup` | `AttackWindup` |
| `AreaActiveTime` | `AttackActiveTime` |
| `AreaCooldown` | `AttackCooldown` |
| `AreaDamage` | `AttackDamage` |

## Экземпляр `skeleton_mage.tres`

| Поле | Значение |
|---|---|
| `Id`, `DisplayName` | `skeleton_mage`, «Скелет-маг» |
| Сила, Ловкость, Интеллект, Выносливость | 0, 0, 0, 0 |
| `StatRules`, `MoveSpeed`, `Armor` | общие `enemy_stat_rules.tres`, бег 3,5 м/с, броня 5 ([[EnemyDef]]) |
| `TurnSpeed` | 540 °/с |
| `AttackRange`, `PreferredRange`, `MinRange` | 9, 7, 4 м |
| `AttackDamage` | 15 |
| `AttackWindup`, `AttackActiveTime`, `AttackCooldown` | 0,8, 0,1, 2,5 с |
| `KnockbackSpeed`, `HitStunDuration` | 6 м/с, 0,3 с |
| `AreaScene` | `mage_area_strike.tscn` |
| `AreaRadius`, `AreaDelay` | 2 м, 1 с |

Отсюда здоровье 20, броня 5, бег 3,5 м/с. Как числа работают в бою: [[SkeletonMage]].

Вложенные правила характеристик своего `Id` не имеют (правило «Данные» 4 в `CLAUDE.md`). Это черновое решение: общие правила врагов задают всем одну скорость бега, а другого способа сделать мага медленнее без правки общих файлов нет.

## Связи

- База: [[EnemyDef]]. Интерфейс: [[IAreaAttackDef]]. Читает [[AreaAttackState]].
- Общий список моделей: [[Модели данных]].
