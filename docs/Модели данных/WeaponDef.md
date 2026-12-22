---
tags: [модель, ресурс]
---

# WeaponDef

Описание оружия. Класс ресурса `Game.Weapons.WeaponDef : Resource`, файл `features/weapons/WeaponDef.cs`, помечен `[GlobalClass]`. Экземпляры лежат в `data/weapons/`. Шаг 5.

Общие для всех типов поля лежат здесь, особенное для типа — в наследниках ресурса, каждый в папке своего типа:

| Наследник | Файл | Что добавляет |
|---|---|---|
| [[MeleeWeaponDef]] | `features/weapons/melee/MeleeWeaponDef.cs` | тайминги замаха |
| [[RangedWeaponDef]] | `features/weapons/ranged/RangedWeaponDef.cs` | сцена и скорость снаряда, время натяжения |
| [[MagicWeaponDef]] | `features/weapons/magic/MagicWeaponDef.cs` | форма атаки (наводящийся снаряд или удар по площади) и её числа |

Поле типа `WeaponDef` принимает любого наследника: в `.tres` записан скрипт конкретного класса. Узел оружия проверяет, что получил нужный ему наследник (у [[MeleeWeapon]] — `MeleeWeaponDef`, у [[RangedWeapon]] — `RangedWeaponDef`, у [[MagicWeapon]] — `MagicWeaponDef`), иначе пишет ошибку.

## Поля

| Поле | Тип | Смысл |
|---|---|---|
| `Id` | `string` | имя файла без `.tres`; после появления сохранений не меняется |
| `DisplayName` | `string` | имя для игрока: HUD ([[WeaponSlotsBar]]) и отладочная панель |
| `Type` | [[WeaponType]] | какая характеристика владельца усиливает урон; в `.tres` числом (1 — ближний бой, 2 — дальнобойное, 3 — магия) |
| `Damage` | `float` | урон оружия на уровне предмета 1, до усиления, крита и брони |
| `AttackSpeed` | `float` | ударов (выстрелов) в секунду при скорости атаки владельца 1; та же единица, что `ItemBaseSpec.AttackSpeed` |
| `Range` | `float` | дальность, м: у ближнего боя дальняя грань зоны удара (по ней [[MeleeWeapon]] строит глубину зоны), у снаряда наибольший путь |
| `Model` | `PackedScene?` | модель оружия для руки владельца: герой кладёт её под `WeaponHold` в `handslot_r` ([[Слоты оружия]]) |
| `ModelTransform` | `Transform3D` | подгонка модели в руке относительно `WeaponHold`; единичный — модель KayKit как есть |
| `WeaponScene` | `PackedScene?` | сцена поведения оружия, её корень — наследник [[Weapon]] |
| `AttackAnimation` | `StringName` | клип владельца для атаки этим оружием (у героя — имя анимации `Knight.glb`) |

`AttackSpeed` ресурса и `Weapon.AttackSpeed` узла — разные числа: первое — темп самого оружия, второе — множитель от характеристики владельца. Задержка между атаками = `1 / WeaponDef.AttackSpeed`, делённая на `Weapon.AttackSpeed`.

## Как попадает в оружие

Узел [[Weapon]] получает ресурс полем `_def` (в сцене) или вызовом `Setup(def)` и копирует числа в свои свойства: `Damage`, `Range`, у наследников — тайминги. Ресурс общий для всех, кто его загрузил, и во время игры не меняется: урон предмета высокого уровня записывается в `Weapon.Damage` после `Setup`, а не в ресурс.

Ресурс ссылается на сцену оружия (`WeaponScene`), поэтому сцена оружия не может ссылаться на ресурс обратно: Godot не загружает циклические ссылки между `.tres` и `.tscn` («Parse Error: Busy»). Ресурс задаёт тот, кто ставит оружие: [[Hero]] создаёт узел из `WeaponScene` и зовёт `Setup(def)` ([[Слоты оружия]]).

## Экземпляры

| Файл | Класс | `Id` | `DisplayName` | `Type` | `Damage` | `AttackSpeed` | `Range` | `WeaponScene` | `AttackAnimation` |
|---|---|---|---|---|---|---|---|---|---|
| `data/weapons/sword.tres` | [[MeleeWeaponDef]] | `sword` | Меч | 1 (`Melee`) | 24 | 1,6666666 (1 / 0,6 с) | 1,9 | `melee/melee_weapon.tscn` | `1H_Melee_Attack_Slice_Horizontal` |
| `data/weapons/axe.tres` | [[MeleeWeaponDef]] | `axe` | Топор | 1 (`Melee`) | 32 | 1,2 (1 / 0,833 с) | 2,1 | `melee/melee_weapon.tscn` | `1H_Melee_Attack_Chop` |
| `data/weapons/bow.tres` | [[RangedWeaponDef]] | `bow` | Лук | 2 (`Ranged`) | 16 | 1,5 (1 / 0,667 с) | 18 | `ranged/ranged_weapon.tscn` | `1H_Ranged_Shoot` |
| `data/weapons/crossbow.tres` | [[RangedWeaponDef]] | `crossbow` | Арбалет | 2 (`Ranged`) | 28 | 0,8 (1 / 1,25 с) | 20 | `ranged/ranged_weapon.tscn` | `1H_Ranged_Shoot` |
| `data/weapons/staff.tres`, `meteor_staff.tres` | [[MagicWeaponDef]] | `staff`, `meteor_staff` | Посох, Метеоритный посох | 3 (`Magic`) | 18, 30 | 1,2, 0,6 | 18, 12 | `magic/magic_weapon.tscn` | `Spellcast_Shoot` |

Числа меча те же, что были в сцене до шага 5: урон 20 (с прохода по балансу на шаге 11 — 24, [[Баланс]]), задержка 0,6 с, дальняя грань зоны удара 1,9 м. `1 / 1,6666666` в `float` даёт ровно `0,6f`. Модели (черновик): меч — `sword_1handed.gltf`, лук — `crossbow_1handed.gltf` (модели лука в паке KayKit нет), посох — `staff.gltf` с `ModelTransform` (наклон на 60° вперёд-вверх, сдвиг 0,26 / 0,15 м: навершие у головы), метеоритный посох — `wand.gltf`; топор (шаг 13) — `axe_1handed.gltf`, арбалет — `crossbow_2handed.gltf` (одноручный уже занят луком), оба без `ModelTransform`. Имена для игрока черновые. Числа лука черновые, сравнение с мечом — в [[RangedWeapon]]; все шесть оружий и смысл чисел топора и арбалета — в [[Оружие героя]].

## Связь с предметами (шаг 9)

`ToSpec()` у `WeaponDef` нет: урон считает [[DamageCalculator]] по числам узла. В Core числа оружия уходят через базу предмета: [[ItemBaseDef]] ссылается на `WeaponDef` (поле `Weapon`), её `ToSpec()` берёт `Type`, `Damage`, `AttackSpeed` и `Range` для [[ItemBaseSpec]]. Базы `sword`, `axe`, `bow`, `crossbow`, `staff`, `meteor_staff` ссылаются на одноимённые ресурсы оружия.

> [!note] План: шаг 9
> Урон оружия на уровне предмета L (`ItemBaseSpec.AtLevel`) владелец запишет в `Weapon.Damage` после `Setup` — ветка применения экипировки.

## Связи

- Узлы, которые его читают: [[Weapon]], [[MeleeWeapon]], [[RangedWeapon]], [[MagicWeapon]].
- Как герой пользуется оружием: [[Оружие героя]].
- Схема: [[Модели данных]], раздел «Оружие».
