---
tags: [класс]
---

# Barrier

Барьер героя — приём мага на ПКМ ([[Барьер]]). Класс `Game.Player.Barrier : Node3D`, реализует [[IHitGuard]], файл `features/player/moves/Barrier.cs`, узел `Barrier` в `hero.tscn` с дочерней сферой `Sphere`. Держит [[BarrierState]], тратит ману и показывает сферу.

## Члены

| Член | Смысл |
|---|---|
| `Setup(StatsComponent stats, ManaComponent mana, HealthComponent health)` | характеристики (предел `BarrierCapacity`), мана (цена) и здоровье (неуязвимость); зовёт `_Ready` героя |
| `SetDef(BarrierMoveDef? def)` | включить барьер с этими числами или убрать (`null`). Тот же ресурс — ничего; поднятый гаснет. Зовёт `Hero.SetupMove` |
| `bool TryRaise()` | поднять. Отказ без траты маны: барьера нет, не подключён, уже поднят, перезарядка, предел не положительный, маны меньше цены |
| `Cancel()` | снять поднятый (смерть героя); перезарядка идёт дальше |
| `Filter`, `FilterHit` | перехват удара ([[IHitGuard]]): поднятый поглощает до остатка с любой стороны, иначе пропускает всё. Пока здоровье героя неуязвимо, тоже пропускает всё: предел не тратится |
| `CatchesUnblockable` | `true`: перехватывает и неблокируемые удары по площади |
| `Available`, `Def` | есть ли барьер, его ресурс ([[BarrierMoveDef]]) |
| `IsActive`, `Capacity`, `Left`, `TimeLeft`, `CooldownLeft`, `Cooldown`, `ManaCost` | состояние и числа |
| `CurrentCapacity` | предел, с которым барьер поднялся бы сейчас: `BarrierCapacity` из характеристик, не меньше 0 |

## Сигналы

- `Raised(float capacity)` — поднят.
- `Absorbed(float absorbed, float left, Vector3 sourcePosition)` — принял удар; `left = 0` — удар его разбил, следом `Ended(true)`.
- `Ended(bool broken)` — погас: разбит ударом или кончилось время (снят).
- `AvailableChanged(bool available)` — барьер появился или пропал.

Слушают [[HeroCombatRelay]] (события боя и звук) и [[BarrierBar]].

## Настройки (`[Export]`)

| Поле | В сцене | Смысл |
|---|---|---|
| `_def` | пусто | числа; задаёт герой через `SetDef` |
| `_sphere` | `Sphere` | меш сферы: виден, только пока барьер поднят |
| `_emptyTransparency` | 0,6 | прозрачность сферы при нулевом остатке; полный барьер — 0, между ними линейно |

Сфера: `SphereMesh` радиус 1,3 м, высота 2,6 м, центр на 1,2 м над ногами, без теней, материал `assets/own/materials/barrier.tres` (`StandardMaterial3D`: альфа, без освещения, без отсечения граней). Таймеры идут в `_PhysicsProcess` (на паузе стоят).
