---
tags: [класс, сцена]
---

# FireballProjectile

Снаряд огненного шара. Класс `Game.Abilities.FireballProjectile` наследует [[Projectile]], файл `features/abilities/active/FireballProjectile.cs`, сцена `features/abilities/active/fireball_projectile.tscn`. Как работает способность: [[Огненный шар]].

## Что делает

Летит как обычный снаряд (стены, дальность, время жизни — от [[Projectile]]), но сам урона не наносит, а взрывается: ставит [[AreaStrike]] без задержки в точке пола под собой. Взрыв бывает:

- при касании зоны получения урона врага (сигнал `AreaEntered` своей зоны атаки);
- о стену, по достижении дальности (это точка прицела) и по времени жизни — по сигналу `Expired` базового класса, `GlobalPosition` в этот момент — точка, где шар погас;
- при поглощении щитом (`Absorbed`).

Урон снаряда 0, поэтому прямое попадание здоровья не трогает: цель получает урон один раз, от взрыва. Но зона атаки с нулевым уроном «не попадает» (`HitboxComponent` не засчитывает удар), и базовый снаряд пролетел бы цель насквозь. Поэтому касание ловится подпиской на `AreaEntered` той же зоны: [[Projectile]] и [[HitboxComponent]] не менялись. После взрыва от касания шар сам выключает зону и полёт и удаляется (закрытый `Finish` базового класса недоступен).

`SetupExplosion(scene, parent, radius, damage, attackerStats, floorY)` задаёт числа взрыва до `Launch`: сцену удара (`area_strike.tscn`), куда его положить, радиус, урон, характеристики атакующего (урон Magic растёт от Интеллекта), высоту пола.

## Сигналы

- `Exploded(Vector3 position, AreaStrike strike)` — шар взорвался; `position` на полу.

## Сцена

```
FireballProjectile  Node3D, скрипт FireballProjectile.cs; _hitbox = HitboxComponent
├─ HitboxComponent  Area3D, сфера 0,3 м, Damage 0, WeaponType 3 (Magic), combat_rules, MaxTargets 1
├─ Core             MeshInstance3D: сфера 0,22 м, светлое ядро без освещения
├─ Glow             MeshInstance3D: сфера 0,4 м, оранжевое свечение (сложение)
└─ Light            OmniLight3D, радиус 4 м
```

Материалы — подресурсы сцены, как у [[AreaStrike]].

## Связи

- Запускает: [[FireballEffect]] по Q/E (через [[RunAbilitiesController]]).
- Числа: [[FireballDef]].
