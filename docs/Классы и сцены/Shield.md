---
tags: [класс]
---

# Shield

Щит героя. Класс `Game.Player.Shield` наследует `Node3D` и реализует [[IHitGuard]], файл `features/player/shield/Shield.cs`. Своей сцены нет: узел `Shield` стоит дочерним у героя в `features/player/hero.tscn`, в начале его координат, поэтому «вперёд» щита — локальная −Z, как у героя.

Держит состояние Core [[ShieldState]], гонит его время в `_PhysicsProcess` и перехватывает удары по зоне получения урона героя: герой в `_Ready` пишет `HurtboxComponent.Guard = _shield`. Когда поднимать и опускать щит, решает [[Hero]]; щит только отказывает, если поднять нельзя. Как работает целиком: [[Блок щитом]].

Надет ли щит, задаёт `ShieldDef`: без него щита нет, ПКМ ничего не делает. В заходе его ставит связка [[HeroProfileBinder]] через `SetDef` (щит-предмет профиля), без связки — значение `_def` из сцены ([[Герой на профиле]]).

## Настройки (`[Export]`)

| Поле | В `hero.tscn` | Смысл |
|---|---|---|
| `_def` | `data/shields/hero_shield.tres` | числа щита ([[ShieldDef]]); пусто — щит не надет: не поднимается и не перехватывает удары |
| `_model` | `../Model/Rig/Skeleton3D/handslot_l/Round_Shield` | меш щита в левой руке рыцаря; виден, пока щит доступен |

Путь `_model` пишет редактор в `.tscn` (значение `[Export]`-поля), в коде путей нет. Модель `Knight.glb` не правится.

## Открытые члены

| Член | Что делает |
|---|---|
| `Setup(StatsComponent stats)` | подписывается на `Changed` характеристик и, если щит надет, создаёт полный щит с максимумом `ShieldDurability`. Звать после `StatsComponent.Setup`; повторный вызов — ошибка в журнале |
| `SetDef(ShieldDef? def)` | надеть щит с этими числами или снять (`null`). Тот же ресурс — ничего; другой — новое состояние: полный, опущен, не пробит (прежнее опускается, при пробитии приходит `BrokenChanged(false)`). Снятие убирает состояние: `DurabilityChanged(0, 0)`. Можно звать и до `Setup` |
| `bool IsEquipped` | надет ли щит (`ShieldDef` задан) |
| `bool WeaponAllows` (чтение и запись) | разрешает ли щит оружие в руках. Пишет герой при смене оружия: `true` только с оружием ближнего боя |
| `bool Raise()` | поднять; `false`, если щит недоступен, пробит, не настроен или без прочности |
| `Lower()` | опустить |
| `Reset()` | полная прочность, не пробит, опущен (оживление героя) |
| `float FilterHit(float damage, in HitSource source)` | перехват с полным источником ([[HitSource]]): то же, что `Filter`, и если поглощено больше нуля — сигнал `Blocked` с атакующим. Зовёт [[HurtboxComponent]] |
| `float Filter(float damage, Vector3 sourcePosition)` | перехват удара ([[IHitGuard]]): если щит поднят, не пробит, доступен и источник в секторе перед ним (`ShieldRules.CanBlockFrom` по `-GlobalBasis.Z` и направлению от `GlobalPosition` к источнику на плоскости XZ) — `ShieldState.Absorb`, иначе весь урон проходит. Неблокируемый удар (`HitboxComponent.Unblockable`, удар по площади) сюда не приходит: зона получения урона не зовёт перехватчик |
| `Durability`, `MaxDurability` | прочность и максимум; до `Setup` — 0 |
| `IsRaised`, `IsBroken`, `BrokenTimeLeft` | состояние щита |
| `MoveSpeedFactor` | множитель бега с поднятым щитом из [[ShieldDef]]; без ресурса — 1 |
| `bool ClassAllows` | разрешает ли щит класс героя: блок щитом — его приём на ПКМ ([[ShieldBlockMoveDef]]). Пишет `Hero.SetupMove` (шаг 13, [[Приёмы на ПКМ]]); по умолчанию `true` |
| `bool Available` | доступен ли щит: `WeaponAllows && ClassAllows && IsEquipped`. Недоступный щит опускается, не поднимается, не перехватывает удары, меш скрыт. Прочность и отсчёт пробития идут как обычно. До шага 9 это свойство было записываемым, его писал герой; теперь он пишет `WeaponAllows` |

## Сигналы

| Сигнал | Когда |
|---|---|
| `DurabilityChanged(float current, float max)` | изменилась прочность или максимум; один раз в конце `Setup` |
| `BrokenChanged(bool broken)` | щит пробит (`true`) или пробитие кончилось (`false`) |
| `RaisedChanged(bool raised)` | щит поднят или опущен |
| `AvailableChanged(bool available)` | изменилась доступность (смена оружия в руках или `SetDef`) |
| `Blocked(float absorbed, Vector3 sourcePosition, StatsComponent? attacker, int weaponType)` | щит принял удар: сколько поглотил, откуда удар, характеристики атакующего (null — неизвестен или уже удалён: стрелок мог исчезнуть, пока летела стрела, а удалённый объект в сигнал движка не передать) и тип его оружия числом ([[WeaponType]], 0 — неизвестен). По нему [[HeroCombatRelay]] поднимает «при блоке» ([[События боя захода]]), его слушает [[Шипы на щите]] |

Сигналы, кроме `Blocked`, пересылают события [[ShieldState]]. Слушает их полоска [[ShieldBar]].

Максимум прочности следует за характеристикой: изменение Силы (или модификатор на `ShieldDurability`) сразу зовёт `ShieldState.SetMaxDurability`. Отрицательная характеристика даёт щит без прочности.

## Связи

- Состояние: [[ShieldState]], числа: [[ShieldDef]] → [[ShieldRules]].
- Перехватывает удары для [[HurtboxComponent]] через [[IHitGuard]].
- Управляет им [[Hero]]; показывает [[ShieldBar]]; надевает и снимает [[HeroProfileBinder]].
