---
tags: [модель, ресурс]
---

# IceWaveDef

Числа ледяной волны — применяемой способности. Класс ресурса `Game.Abilities.IceWaveDef : AbilityDef`, файл `features/abilities/active/IceWaveDef.cs`. Экземпляр `data/abilities/ice_wave.tres`. Как работает: [[Ледяная волна]]. Эффект на заход — [[IceWaveEffect]].

| Поле | Единицы | В `ice_wave.tres` | Смысл |
|---|---|---|---|
| `ManaCost` | мана | 25 | цена применения |
| `Cooldown` | с | 6 | перезарядка |
| `Damage` | урон | 12 | урон до усиления Интеллектом, крита и брони (тип Magic) |
| `Radius` | м | 3,5 | радиус круга |
| `Distance` | м | 3 | на сколько впереди героя (к прицелу) центр круга |
| `SlowPercent` | доля | 0,5 | на сколько падает скорость бега: 0,5 — вдвое |
| `SlowDuration` | с | 3 | сколько длится замедление |
| `StrikeScene` | сцена | `active/ice_wave_strike.tscn` | удар, корень [[AreaStrike]] |

Остальные поля — от [[AbilityDef]]: `Kind` = 2, `Weapon` = 0, `MaxTakes` = 1. Числа черновые.
