---
tags: [модель, ресурс]
---

# RangedWeaponDef

Описание дальнобойного оружия. Класс ресурса `Game.Weapons.RangedWeaponDef : WeaponDef`, файл `features/weapons/ranged/RangedWeaponDef.cs`, помечен `[GlobalClass]`. К общим полям [[WeaponDef]] добавляет снаряд и время натяжения. Читает [[RangedWeapon]] в `Setup`.

## Поля

| Поле | По умолчанию | Смысл |
|---|---|---|
| `ProjectileScene` | пусто | сцена снаряда, её корень — [[Projectile]]; обычно общая `features/weapons/projectiles/projectile.tscn` |
| `ProjectileSpeed` | 25 м/с | скорость снаряда |
| `DrawTime` | 0,2 с | от начала выстрела (`AttackStarted`) до вылета снаряда |

Остальное берётся из общих полей: дальность полёта — `Range`, темп — `AttackSpeed` (цикл выстрела `1 / AttackSpeed`), урон — `Damage`, тип `Type` = 2 (`Ranged`: урон усиливает `RangedPower` от Ловкости).

`DrawTime` задан при скорости атаки владельца 1, как тайминги [[MeleeWeaponDef]]: оружие делит его на `Weapon.AttackSpeed`, так же как цикл. Допустимо `DrawTime ≤ 1 / AttackSpeed`; нарушение `RangedWeapon.Setup` сообщает предупреждением (снаряд не вылетел бы никогда). Без `ProjectileScene` — ошибка, оружие не стреляет.

## Экземпляр

`data/weapons/bow.tres` (`Id` `bow`), числа черновые:

| Поле | Значение |
|---|---|
| `Type` | 2 (`Ranged`) |
| `Damage` | 16 |
| `AttackSpeed` | 1,5 (цикл 0,667 с) |
| `Range` | 18 м |
| `ProjectileScene` | `features/weapons/projectiles/projectile.tscn` |
| `ProjectileSpeed` | 25 м/с (18 м за 0,72 с) |
| `DrawTime` | 0,2 с |
| `WeaponScene` | `features/weapons/ranged/ranged_weapon.tscn` |
| `Model` | `assets/third_party/kaykit_adventurers/props/crossbow_1handed.gltf`: модели лука в паке нет, есть одноручный арбалет |
| `AttackAnimation` | `1H_Ranged_Shoot` (клип `Knight.glb`, 1,07 с) |

Почему такие числа и как лук соотносится с мечом: [[RangedWeapon]], раздел «Черновые числа и сравнение с мечом».

Второй экземпляр — `data/weapons/crossbow.tres` (`Id` `crossbow`, шаг 13, класс лучник): урон 28, 0,8 выстрела в секунду (цикл 1,25 с), дальность 20 м, болт 40 м/с (20 м за 0,5 с), натяжение 0,35 с, та же сцена снаряда и оружия, модель `crossbow_2handed.gltf` (одноручный арбалет уже у лука), клип `1H_Ranged_Shoot`. Почему такие числа: [[Оружие героя]], [[Баланс]].

## Связи

- Базовый ресурс: [[WeaponDef]].
- Узел: [[RangedWeapon]].
- Снаряд: [[Projectile]], [[Снаряды]].
