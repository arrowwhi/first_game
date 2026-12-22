---
tags: [класс]
---

# Weapon

Общий базовый класс оружия. `Game.Weapons.Weapon` — абстрактный наследник `Node3D`, файл `features/weapons/Weapon.cs`. Своей сцены нет: корень каждой сцены оружия — наследник (`MeleeWeapon`, `RangedWeapon`, `MagicWeapon`).

Владелец (герой, позже враги) пользуется оружием только через этот класс и не знает его типа: зовёт `TryAttack` с прицелом [[WeaponAim]], слушает `AttackStarted`, передаёт характеристики и скорость атаки. Как это устроено у героя: [[Оружие героя]].

Оружие ставится дочерним узлом владельца в его начало координат; «вперёд» — локальная −Z владельца. О владельце не знает: папка `weapons/` не упоминает `player/` и `enemies/` (правила зависимостей в `CLAUDE.md`).

## Наследники

| Класс | Сцена | Заметка |
|---|---|---|
| `MeleeWeapon` | `features/weapons/melee/melee_weapon.tscn` | [[MeleeWeapon]] |
| `RangedWeapon` | `features/weapons/ranged/ranged_weapon.tscn` | [[RangedWeapon]] |
| `MagicWeapon` | `features/weapons/magic/magic_weapon.tscn` | [[MagicWeapon]] |

Наследник обязан реализовать `IsBusy`, `TryAttack(in WeaponAim)` и `Cancel()`; переопределяет `Setup`, если у его [[WeaponDef]] есть свои поля, и `ActionDuration`, если у атаки есть видимое действие.

## Настройки (`[Export]`)

| Поле | По умолчанию | Смысл |
|---|---|---|
| `_def` (`protected`) | пусто | [[WeaponDef]]; если задан, `_Ready` вызывает `Setup(_def)` |
| `TargetHurtboxMask` | `Layers.EnemyHurtbox` (16) | кого бьёт оружие: маска зон получения урона; враги поставят `Layers.HeroHurtbox` |

Без `_def` и без вызова `Setup` до `_Ready` оружие пишет ошибку: чисел нет.

## Открытые члены

| Член | Что делает |
|---|---|
| `WeaponDef? Def` | Описание, с которым оружие настроено. |
| `virtual void Setup(WeaponDef def)` | Применяет числа: `Damage = def.Damage`, `Range = def.Range`, у наследника — своё. Можно звать до и после добавления в дерево; после него `_Ready` уже не настраивает второй раз. Затирает прежний `Damage`. |
| `float Damage` | Урон оружия сейчас: до усиления, крита и брони. Пишет `Setup`; предмет высокого уровня перепишет после `Setup` (шаг 9, план). |
| `float Range` | Дальность, м, из `Def.Range`. |
| `float AttackSpeed` | Множитель скорости атаки от характеристики владельца: 2 — все тайминги вдвое короче. Не положительное значение записывается как 1. Не путать с `WeaponDef.AttackSpeed`. |
| `virtual void SetWielder(StatsComponent stats)` | Характеристики владельца: от них усиление урона и крит у всех зон и снарядов оружия. |
| `void SetCritSeed(int seed)` | Новый генератор крита с этим зерном, действует сразу: уходит в зоны атаки оружия (`OnCritRandomChanged`) и во все следующие снаряды; уже летящие держат прежний. Один генератор на оружие — серия критов повторяема. |
| `Node? ProjectileParent` | Куда класть снаряды и эффекты в мире. Пусто — текущая сцена дерева (`GetTree().CurrentScene`), а без неё корень дерева. |
| `bool Enabled` | Выключенное оружие не начинает атаку; запись `false` прерывает текущую (`Cancel`). Задержка до следующей атаки у выключенного идёт дальше: так герой держит второй слот ([[Слоты оружия]]), и смена туда-обратно задержку не обходит. |
| `abstract bool IsBusy` | Идёт видимое действие атаки (замах, натяжение, каст): владелец в это время не поворачивается и бежит медленнее. Задержка до следующей атаки — «не готово» (`TryAttack` вернёт `false`), но не «занято». |
| `virtual float ActionDuration` | Длительность видимого действия при скорости атаки 1, с: в неё владелец укладывает клип атаки. У базы 0 — «неизвестно», клип просто ускоряется со скоростью атаки. Меч — замах, лук — весь цикл, посох — каст. |
| `abstract bool TryAttack(in WeaponAim aim)` | Начать атаку по прицелу [[WeaponAim]]. `false`, если не начата: выключено, идёт атака, не кончилась задержка. `in` — передача по ссылке только для чтения, как `const WeaponAim&` в C++. |
| `bool TryAttackAt(Vector3 aimPoint, Vector3 floorPoint)` | То же с прицелом «есть» из двух точек. Для GDScript-проверок: метод с `WeaponAim` из GDScript не виден. |
| `abstract void Cancel()` | Прервать атаку и прислать `AttackEnded`. Без атаки ничего не делает, задержку не сбрасывает. |

### Точка прицела

Прицел [[WeaponAim]] собирает владелец: `AimPoint` — на плоскости прицела (у героя высота груди, `_aimPlaneHeight` над ногами, см. [[Прицел по курсору]]), `FloorPoint` — пол под курсором, `HasAim` — есть ли прицел. Как его понимает тип оружия:

- ближний бой бьёт вперёд по взгляду владельца и прицел не смотрит;
- дальнобойное ([[RangedWeapon]]) стреляет в сторону `AimPoint` по горизонтали: направление от оси владельца к точке, снаряд вылетает из своей точки вылета;
- магия: наводящийся снаряд вылетает в сторону `AimPoint` по горизонтали, удар по площади бьёт в `FloorPoint`, подтянутую на `Range` ([[Магическое оружие]]).

Оружие к камере не обращается.

## Для наследников (`protected`)

| Член | Что делает |
|---|---|
| `StatsComponent? Wielder` | Характеристики владельца из `SetWielder`. |
| `virtual void OnCritRandomChanged()` | `CritRandom` заменён (`SetCritSeed`). Наследник с постоянными зонами атаки передаёт его в них (`HitboxComponent.SetCritRandom`); у базы пусто. |
| `System.Random CritRandom` | Генератор крита оружия; передавать во все свои зоны (`HitboxComponent.SetCritRandom`) и снаряды. |
| `void RelayHit(target, damage, isCritical)` | Переслать попадание своей зоны или снаряда в `HitLanded` оружия. На дочерние зоны — `+=`; на то, что может пережить оружие, — `Connect` (см. «Устройство»). |
| `Node GetProjectileParent()` | `ProjectileParent`, иначе текущая сцена, иначе корень дерева. |
| `Projectile SpawnProjectile(PackedScene scene, Vector3 position, Vector3 direction, float speed)` | Создаёт [[Projectile]] из сцены, кладёт в `GetProjectileParent()`, запускает с числами оружия (`Damage`, `Def.Type` — без `Def` тип остаётся из сцены снаряда, `Range` как дальность, `Wielder`, `TargetHurtboxMask`, `CritRandom`) и связывает его `Hit` с `RelayHit` через `Connect`. Возвращает снаряд: его можно донастроить до ближайшего физического кадра. |
| `Projectile SpawnExtraProjectile(PackedScene scene, Vector3 position, Vector3 direction, float speed, float damageFactor)` | То же, что `SpawnProjectile`, но урон × `damageFactor` и без сигнала `ProjectileFired`: для дополнительных снарядов способностей ([[Раздвоение стрелы]]). В конце шлёт `ProjectileSpawned`. `SpawnProjectile` вызывает его с множителем 1 и затем шлёт `ProjectileFired`. |
| `EmitSignalAttackStarted()`, `EmitSignalAttackEnded()` | Сигналы атаки; генерируются Godot из `[Signal]`. |

## Сигналы

- `AttackStarted()` — атака начата. Владелец по нему запускает клип атаки.
- `AttackEnded()` — атака кончилась сама или прервана.
- `HitLanded(HurtboxComponent target, float damage, bool isCritical)` — урон нанесён любой зоной атаки или снарядом этого оружия: приходит на каждый удар меча и на каждое попадание каждого снаряда, выпущенного через `SpawnProjectile`. Повторяет `HitLanded` зоны ([[HitboxComponent]]) и `Hit` снаряда с теми же аргументами. Если оружие удалили, пока снаряд летит, снаряд всё равно долетает и наносит урон, а сигнал оружия просто не приходит — без ошибок. [[Hero]] пересылает его дальше как `DamageDealt`.
- `ProjectileSpawned(Projectile projectile)` — любой снаряд оружия запущен: и обычный выстрел, и дополнительный снаряд способности. Приходит раньше `ProjectileFired`. По нему [[HeroCombatRelay]] поднимает «снаряд выпущен» ([[События боя захода]]): так пробивание, рикошет, взрыв посоха и цепная молния цепляются к каждому снаряду, в том числе ко второй стреле раздвоения.
- `ProjectileFired(Projectile projectile)` — обычный выстрел снарядом (`SpawnProjectile`): снаряд уже запущен. Дополнительные снаряды (`SpawnExtraProjectile`) его не шлют. [[Hero]] пересылает его как `ShotFired(weapon, projectile)` — событие «при выстреле» для способностей ([[События боя захода]]).

## Устройство

- На свою зону атаки (дочерний узел) оружие подписывается обычным `+=`. На снаряд — движковой связью `Connect(Projectile.SignalName.Hit, Callable.From(RelayHit))`: снаряд может пережить оружие. Подписка `+=` на сигнал C# хранится внутри источника, и после удаления оружия вызов упал бы с `ObjectDisposedException` (проверено). У связи через `Connect` объект — само оружие, и движок рвёт её, когда оружие удаляют.
- Защита от двойной настройки: флаг «настроено» ставит `Setup`, `_Ready` его проверяет. Иначе `_Ready` затёр бы `Damage`, записанный между `Setup` и добавлением в дерево.

## Связи

- Числа: [[WeaponDef]]. Наследники: [[MeleeWeapon]], [[RangedWeapon]], [[MagicWeapon]], тестовый `ProjectileTestWeapon` ([[ProjectileTest]]). Снаряд: [[Projectile]].
- Владелец: [[Hero]] ([[Оружие героя]], [[Слоты оружия]]).
- Путь урона: [[Урон через зоны]].
