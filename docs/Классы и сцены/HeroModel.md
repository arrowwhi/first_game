---
tags: [класс, сцена]
---

# HeroModel

Модель героя: корень сцены-обёртки персонажа KayKit. Класс `Game.Player.HeroModel` наследует `Node3D`, файл `features/player/models/HeroModel.cs`. Своего поведения нет: скрипт только описывает, куда герой кладёт оружие и где меш щита. Один скрипт на три сцены (исключение из правила «сцена и скрипт корня совпадают», записано в `CLAUDE.md`).

Какую модель носит герой, задают данные класса ([[HeroClassDef]], поле `Model`), ставит её `Hero.SetupModel` ([[Модель героя]]).

## Сцены-обёртки

Каждая сцена наследует `.glb` персонажа (корень сцены — экземпляр модели, как «New Inherited Scene» в редакторе), поэтому пути внутри модели те же, что у самого `.glb`: `Rig/Skeleton3D`, `AnimationPlayer`, `Rig/Skeleton3D/handslot_r`, `Rig/Skeleton3D/handslot_l`. Сама модель не правится: пропы скрыты переопределением `visible = false` в сцене-обёртке.

| Сцена | Модель | Класс | Скрыто | Видно всегда | Меш щита |
|---|---|---|---|---|---|
| `knight_model.tscn` | `Knight.glb` | воин; герой без класса | `1H_Sword_Offhand`, `Badge_Shield`, `Rectangle_Shield`, `Spike_Shield` (левая рука), `1H_Sword`, `2H_Sword` (правая) | тело, голова, шлем `Knight_Helmet`, плащ `Knight_Cape` | встроенный `Round_Shield` |
| `rogue_model.tscn` | `Rogue.glb` | лучник | `Knife_Offhand` (левая), `1H_Crossbow`, `2H_Crossbow`, `Knife`, `Throwable` (правая) | тело, голова с капюшоном, плащ `Rogue_Cape` | добавлен `Round_Shield` — проп `props/shield_round.gltf` |
| `mage_model.tscn` | `Mage.glb` | маг | `Spellbook`, `Spellbook_open` (левая), `1H_Wand`, `2H_Staff` (правая) | тело, голова, шляпа `Mage_Hat`, плащ `Mage_Cape` | добавлен `Round_Shield` — проп `props/shield_round.gltf` |

В каждой сцене под `Rig/Skeleton3D/handslot_r` добавлен узел `WeaponHold` (`Node3D`): поворот на 180° вокруг Y и подъём на 0,033 м — положение встроенного меча рыцаря ([[Модели KayKit]]). Кость `handslot.r` у трёх моделей одна и та же, поэтому хват общий.

Щит у разбойника и мага — тот же меш, что встроенный у рыцаря (`shield_round.gltf` совпадает с `Round_Shield` по вершинам и границам), на той же кости `handslot.l` с тем же сдвигом (0; 0,017; 0,156) м. По данным щит есть только у воина, но модель его держит: если классу с другой моделью дать блок щитом, щит будет в руке. Скрыт по умолчанию, показывает его [[Shield]], пока щит доступен.

## Настройки (`[Export]`)

| Поле | Значение в сценах | Смысл |
|---|---|---|
| `_weaponHold` | `Rig/Skeleton3D/handslot_r/WeaponHold` | куда герой кладёт модели оружия |
| `_shield` | `Rig/Skeleton3D/handslot_l/Round_Shield` | меш щита в левой руке; можно не задавать |

## Открытые члены

| Член | Что делает |
|---|---|
| `Node3D WeaponHold` | держатель оружия в правой руке |
| `Node3D? ShieldModel` | меш щита в левой руке; `null` — щита у модели нет |

## Связи

- Экземпляр `knight_model.tscn` стоит узлом `Model` в `features/player/hero.tscn` ([[Hero]]); в заходе его заменяет модель класса.
- Ссылки на сцены — в `data/classes/*.tres` ([[HeroClassDef]]).
- Проверка: `checks/player/hero_models.gd` ([[Модель героя]]).
