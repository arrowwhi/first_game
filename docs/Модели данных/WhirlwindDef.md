---
tags: [модель, ресурс]
---

# WhirlwindDef

Числа вихря клинков — применяемой способности. Класс ресурса `Game.Abilities.WhirlwindDef : AbilityDef`, файл `features/abilities/active/WhirlwindDef.cs`. Экземпляр `data/abilities/whirlwind.tres`. Как работает: [[Вихрь клинков]]. Эффект на заход — [[WhirlwindEffect]].

| Поле | Единицы | В `whirlwind.tres` | Смысл |
|---|---|---|---|
| `ManaCost` | мана | 15 | цена применения |
| `Cooldown` | с | 3,5 | перезарядка |
| `Damage` | урон | 25 | урон удара до усиления Силой, крита и брони (тип Melee) |
| `Radius` | м | 3 | радиус круга вокруг героя |
| `StrikeScene` | сцена | `active/whirlwind_strike.tscn` | удар, корень [[AreaStrike]] |

Остальные поля — от [[AbilityDef]]: `Kind` = 2, `Weapon` = 0 (общая), `MaxTakes` = 1. Числа черновые; усиления их не меняют, а умножают в эффекте ([[Усиления применяемых]]).
