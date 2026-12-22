---
tags: [модель, ресурс]
---

# BossDef

Числа босса. Класс ресурса `Game.Enemies.BossDef : EnemyDef, IDashDef, IAreaAttackDef`, файл `features/enemies/boss/BossDef.cs`, `[GlobalClass]`. Всё из [[EnemyDef]] (общие поля атаки — обычный удар клинком), числа рывка через [[IDashDef]], удара по площади через [[IAreaAttackDef]], свои — серии, призыва и выбора приёма. Экземпляр — `data/enemies/skeleton_boss.tres`, его читает сцена [[SkeletonBoss]].

Интерфейсы, а не общий базовый класс: в C# у класса один базовый класс, а интерфейсов сколько угодно (в C++ это наследование от нескольких абстрактных классов без полей). Так [[DashState]] из `elite/` и [[AreaAttackState]] из `mage/` работают у босса без правок.

## Поля

| Группа | Поле | В `skeleton_boss.tres` | Смысл |
|---|---|---|---|
| Рывок | `DashWindup`, `DashSpeed` | 0,8 с; 15 м/с | [[IDashDef]] |
| | `DashMinRange`, `DashMaxRange` | 4,5 м; 11 м | |
| | `DashDamage`, `DashRecovery`, `DashCooldown` | 35; 1,4 с; 7 с | |
| Удар по площади | `AreaScene` | `features/enemies/boss/boss_area_strike.tscn` | зелёный круг |
| | `AreaRange` | 14 м | дальность каста |
| | `AreaWindup`, `AreaActiveTime` | 0,9 с; 0,3 с | у серии активная фаза длиннее на (кругов − 1) × `AreaSeriesInterval` |
| | `AreaCooldown` | 1,2 с | стойка после серии; не меньше `AreaDelay` |
| | `AreaDamage`, `AreaRadius`, `AreaDelay` | 25; 2,2 м; 1,1 с | |
| | `AreaSeriesCount`, `AreaSeriesCountEnraged` | 3; 5 | кругов за каст, во второй фазе |
| | `AreaSeriesInterval` | 0,45 с | между кругами серии |
| | `AreaRecastDelay` | 7 с | от начала каста до следующего; держит [[BossChaseState]] |
| Призыв | `SummonScene` | `skeleton_minion.tscn` | кого призывать; корень — [[Enemy]] |
| | `SummonCount`, `SummonRadius` | 3; 3 м | сколько и на каком кольце вокруг босса |
| | `SummonWindup`, `SummonRecovery` | 1,5 с; 0,8 с | подготовка и пауза |
| | `SummonCooldown`, `SummonCooldownEnraged` | 14 с; 8 с | от начала подготовки до следующего призыва |
| | `SummonFirstDelay` | 5 с | первый призыв после появления |
| Выбор приёма | `SpecialGap` | 1 с | пауза после приёма до следующего приёма |
| | `EnragedHealthFraction` | 0,5 | вторая фаза при здоровье не больше этой доли |

Метод `IsEnraged(current, max)` — вторая фаза при этом здоровье; зовут [[BossAreaAttackState]] и [[BossSummonState]] в начале приёма.

Времена удара по площади (каст, активная фаза, интервал серии, стойка) делятся на скорость атаки врага, как у мага ([[EnemyAttackState]]). Времена рывка, призыва и пауз выбора — нет.

Общие поля `EnemyDef` экземпляра: `IsBoss` = да, `DisplayName` = «Король-некромант», Выносливость 138 (здоровье 1400), удар 2,6 м / 30 урона / 0,6 / 0,25 / 1,4 с, отброса и оглушения нет. Правила характеристик — копия правил элиты подресурсом (`MoveSpeed` 3,6, `Armor` 10), черновое решение до общих правил врагов. Числа черновые, баланс — шаг 11.

Связи: [[Приёмы босса]], [[SkeletonBoss]].
