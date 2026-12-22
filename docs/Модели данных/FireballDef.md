---
tags: [модель, ресурс]
---

# FireballDef

Числа огненного шара — применяемой способности. Класс ресурса `Game.Abilities.FireballDef : AbilityDef`, файл `features/abilities/active/FireballDef.cs`. Экземпляр `data/abilities/fireball.tres`. Как работает: [[Огненный шар]]. Эффект на заход — [[FireballEffect]] (`CreateEffect()`).

| Поле | Единицы | В `fireball.tres` | Смысл |
|---|---|---|---|
| `ManaCost` | мана | 20 | цена применения |
| `Cooldown` | с | 4 | перезарядка |
| `Damage` | урон | 40 | урон взрыва до усиления `MagicPower` (Интеллект), крита и брони |
| `Speed` | м/с | 14 | скорость снаряда |
| `MaxRange` | м | 16 | дальше точка прицела не уводит |
| `Radius` | м | 2,5 | радиус взрыва |
| `ProjectileScene` | сцена | `active/fireball_projectile.tscn` | снаряд, корень [[FireballProjectile]] |
| `ExplosionScene` | сцена | `area_strike.tscn` | взрыв, корень [[AreaStrike]] |

Остальные поля — от [[AbilityDef]]: `Kind` = 2 (применяемая), `Weapon` = 0 (общая), `MaxTakes` = 1. Числа черновые. Усиления ресурс не меняют: цену, урон и радиус умножает эффект ([[Усиления применяемых]]).
