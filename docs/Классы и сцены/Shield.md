---
tags: [класс]
---

# Shield

Щит героя. Класс `Game.Player.Shield` наследует `Node3D` и реализует [[IHitGuard]], файл `features/player/shield/Shield.cs`. Своей сцены нет: узел `Shield` стоит дочерним у героя в `features/player/hero.tscn`, в начале его координат, поэтому «вперёд» щита — локальная −Z, как у героя.

Держит состояние Core [[ShieldState]], гонит его время в `_PhysicsProcess` и перехватывает удары по зоне получения урона героя: герой в `_Ready` пишет `HurtboxComponent.Guard = _shield`. Когда поднимать и опускать щит, решает [[Hero]]; щит только отказывает, если поднять нельзя. Как работает целиком: [[Блок щитом]].

## Настройки (`[Export]`)

| Поле | В `hero.tscn` | Смысл |
|---|---|---|
| `_def` | `data/shields/hero_shield.tres` | числа щита ([[ShieldDef]]); без них щит не работает и не перехватывает удары |
| `_model` | `../Model/Rig/Skeleton3D/handslot_l/Round_Shield` | меш щита в левой руке рыцаря; виден, пока щит доступен |

Путь `_model` пишет редактор в `.tscn` (значение `[Export]`-поля), в коде путей нет. Модель `Knight.glb` не правится.

## Открытые члены

| Член | Что делает |
|---|---|
| `Setup(StatsComponent stats)` | создаёт полный щит с максимумом `ShieldDurability` из характеристик и подписывается на их `Changed`. Звать после `StatsComponent.Setup`; повторный вызов — ошибка в журнале |
| `bool Raise()` | поднять; `false`, если щит недоступен, пробит, не настроен или без прочности |
| `Lower()` | опустить |
| `Reset()` | полная прочность, не пробит, опущен (оживление героя) |
| `float Filter(float damage, Vector3 sourcePosition)` | перехват удара ([[IHitGuard]]): если щит поднят, не пробит, доступен и источник в секторе перед ним (`ShieldRules.CanBlockFrom` по `-GlobalBasis.Z` и направлению от `GlobalPosition` к источнику на плоскости XZ) — `ShieldState.Absorb`, иначе весь урон проходит. Неблокируемый удар (`HitboxComponent.Unblockable`, удар по площади) сюда не приходит: зона получения урона не зовёт перехватчик |
| `Durability`, `MaxDurability` | прочность и максимум; до `Setup` — 0 |
| `IsRaised`, `IsBroken`, `BrokenTimeLeft` | состояние щита |
| `MoveSpeedFactor` | множитель бега с поднятым щитом из [[ShieldDef]]; без ресурса — 1 |
| `bool Available` (чтение и запись) | доступен ли щит. Пишет герой при смене оружия: `true` только с оружием ближнего боя. Недоступный щит опускается, не поднимается, не перехватывает удары, меш скрыт. Прочность и отсчёт пробития идут как обычно |

## Сигналы

| Сигнал | Когда |
|---|---|
| `DurabilityChanged(float current, float max)` | изменилась прочность или максимум; один раз в конце `Setup` |
| `BrokenChanged(bool broken)` | щит пробит (`true`) или пробитие кончилось (`false`) |
| `RaisedChanged(bool raised)` | щит поднят или опущен |
| `AvailableChanged(bool available)` | изменилась доступность |

Сигналы пересылают события [[ShieldState]]. Слушает их полоска [[ShieldBar]].

Максимум прочности следует за характеристикой: изменение Силы (или модификатор на `ShieldDurability`) сразу зовёт `ShieldState.SetMaxDurability`. Отрицательная характеристика даёт щит без прочности.

## Связи

- Состояние: [[ShieldState]], числа: [[ShieldDef]] → [[ShieldRules]].
- Перехватывает удары для [[HurtboxComponent]] через [[IHitGuard]].
- Управляет им [[Hero]]; показывает [[ShieldBar]].
