---
tags: [класс]
---

# RunAbilitiesController

Способности одного захода. Класс `Game.Abilities.RunAbilitiesController` наследует `Node`, файл `features/abilities/RunAbilitiesController.cs`. В `run.tscn` — дочерний узел `Abilities` корня [[RunController]], поле `_pool` = `data/abilities/ability_pool.tres` ([[AbilityPoolDef]]).

## Что делает

- Владеет [[RunAbilities]] (Core) — единственным состоянием правил выбора захода: что взято, что в слотах Q и E. Перезапуск захода — перезагрузка сцены, всё создаётся заново: слоты, счётчики, эффекты, модификаторы героя и мана сбрасываются сами.
- Строит предложения через [[AbilityOffer]] по набору [[AbilityPool]] с типами двух надетых оружий героя (`Hero.GetWeapon(0/1)`) и переданным `System.Random`.
- Держит эффекты взятых способностей ([[AbilityEffect]]) по Id. При первом взятии просит эффект у ресурса (`AbilityDef.CreateEffect()`), отдаёт ему контекст захода ([[AbilityContext]]) и подключает; на каждое взятие зовёт `effect.Take(times)`. Что делает способность, знает эффект, контроллер ветвлений по типу ресурса не имеет ([[Схема способностей]]). Ресурс без эффекта (`CreateEffect` вернул `null`) берётся без действия, с предупреждением.
- Эффекты подключены, пока контроллер в дереве: `_ExitTree` отключает их в обратном порядке (отписки, снятие модификаторов по источнику), `_EnterTree` подключает снова.
- Читает Q/E (`ability_1`, `ability_2`) в `_UnhandledInput` и применяет способность слота — её [[ActiveAbilityEffect]]. Общие проверки здесь: не срабатывает, если слот пуст, идёт перезарядка, эффект отказал (`CanActivate`), не хватает маны (мана не тратится), герой мёртв или заход окончен (`Enabled == false`, снимает [[RunController]] на победе и поражении). Затем тратит `ManaCost`, ставит перезарядку `Cooldown` (оба — итог с усилениями) и зовёт `Activate()`.
- Ведёт перезарядку слотов в `_PhysicsProcess`.
- Владеет эффектами узлов дерева талантов (`RunTalentEffects`, [[TalentEffect]]): создаёт в `Setup` по ресурсу дерева и рангам захода, подключает и отключает вместе с эффектами способностей.

`Setup(Hero hero, RunCombatEvents events, Random rng, RunTalents? talents = null)` зовёт [[RunController]] в `StartRun`, до первого выбора; там же создаётся [[AbilityContext]] — в него передаётся и `GetEffect` как поиск эффекта по Id (`FindEffect`): так усиление находит эффект своей применяемой ([[Усиления применяемых]]). Без набора или с ошибкой данных набора — ошибка в журнале, способностей нет. Ошибка данных одной способности (`AbilityDef.DataError`, например испорченный `Param` у [[ActiveUpgradeDef]]) — ошибка в журнале, набор работает. Туда же идут таланты захода ([[RunTalents]]).

## Открытые члены

Слоты — числа 0 (Q) и 1 (E), чтобы их видел GDScript; в Core это `ActiveSlot`.

| Член | Что делает |
|---|---|
| `IReadOnlyList<AbilityDef> RollActiveOffer()` | выбор применяемой: до трёх ещё не взятых применяемых |
| `IReadOnlyList<AbilityDef> RollRegularOffer()` | обычный выбор: до трёх пассивных и усилений |
| `bool Take(string id)` | взять способность и применить эффект; нельзя — `false` и предупреждение |
| `bool CanTake(string id)` | можно ли взять сейчас |
| `int TimesTaken(string id)` | сколько раз взята |
| `AbilityDef? GetDef(string id)` | ресурс из набора |
| `AbilityEffect? GetEffect(string id)` | эффект взятой способности (только из C#: для GDScript тип не виден) |
| `TalentEffect? GetTalentEffect(string nodeId)` | эффект узла дерева талантов ([[TalentEffect]]); `null` — дерева или эффекта нет. Только из C# |
| `AbilityDef? GetSlotDef(int slot)` | что в слоте |
| `float GetCooldownLeft(int slot)`, `float GetCooldownFraction(int slot)` | остаток перезарядки, с, и его доля (1 — только что применена) |
| `float GetManaCost(int slot)`, `bool HasManaFor(int slot)` | цена слота (`ActiveAbilityEffect.ManaCost`, с усилениями) и хватает ли маны |
| `bool TryUseSlot(int slot)` | применить способность слота: тот же путь, что клавиша. При заблокированном вводе героя (`Hero.IsInputLocked`, шаг 14: переход между комнатами, [[Переход между комнатами]]) — `false`, мана и перезарядка не тратятся |
| `bool Enabled` | можно ли применять по Q/E |
| `AbilityContext? Context` | контекст захода ([[AbilityContext]]); `null` — `Setup` не прошёл. Только из C# |
| `bool IsSetUp` | `Setup` прошёл |

## Сигналы

- `AbilityTaken(string id, int times)` — способность взята, эффект уже получил взятие.
- `ActiveSlotFilled(int slot, string id)` — применяемая встала в слот; после `AbilityTaken`.
- `ActiveUsed(int slot, string id)` — способность слота применена.

## Связи

- Модель для [[AbilitySlotsBar]] (значки Q/E) и, через [[RunController]], для [[AbilityChoiceScreen]] (счётчики «взято N из M»).
- Выбор в заходе: [[Выбор способности]]. Схема эффектов: [[Схема способностей]].
- Тестовая сцена: [[AbilityTest]].
