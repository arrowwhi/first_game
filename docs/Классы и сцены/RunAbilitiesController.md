---
tags: [класс]
---

# RunAbilitiesController

Способности одного захода. Класс `Game.Abilities.RunAbilitiesController` наследует `Node`, файл `features/abilities/RunAbilitiesController.cs`. В `run.tscn` — дочерний узел `Abilities` корня [[RunController]], поле `_pool` = `data/abilities/ability_pool.tres` ([[AbilityPoolDef]]).

## Что делает

- Владеет [[RunAbilities]] (Core) — единственным состоянием способностей захода: что взято, что в слотах Q и E. Перезапуск захода — перезагрузка сцены, всё создаётся заново: слоты, счётчики, модификаторы героя и мана сбрасываются сами.
- Строит предложения через [[AbilityOffer]] по набору [[AbilityPool]] с типами двух надетых оружий героя (`Hero.GetWeapon(0/1)`) и переданным `System.Random`.
- Применяет эффект взятой способности «в лоб» — switch по типу ресурса, общего интерфейса нет (`CLAUDE.md`, «Сознательно отложено»):
  - [[CritChanceDef]] — модификатор `CritChance` + `BonusPerTake` на `hero.Stats.Block` за каждое взятие; источник модификатора — сам контроллер;
  - [[SplitArrowDef]] — запоминает числа; дальше работает по `RunCombatEvents.ShotFired` ([[Раздвоение стрелы]]);
  - [[FireballDef]] — ничего: применяемая встаёт в слот и применяется по Q/E ([[Огненный шар]]).
- Читает Q/E (`ability_1`, `ability_2`) в `_UnhandledInput` и применяет способность слота. Не срабатывает, если слот пуст, идёт перезарядка, не хватает маны (мана не тратится), герой мёртв или заход окончен (`Enabled == false`, снимает [[RunController]] на победе и поражении).
- Ведёт перезарядку слотов в `_PhysicsProcess`.

`Setup(Hero hero, RunCombatEvents events, Random rng)` зовёт [[RunController]] в `StartRun`, до первого выбора. Без набора или с ошибкой данных набора — ошибка в журнале, способностей нет. Подписка на `events.ShotFired` снимается в `_ExitTree` и восстанавливается в `_EnterTree`.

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
| `AbilityDef? GetSlotDef(int slot)` | что в слоте |
| `float GetCooldownLeft(int slot)`, `float GetCooldownFraction(int slot)` | остаток перезарядки, с, и его доля (1 — только что применена) |
| `float GetManaCost(int slot)`, `bool HasManaFor(int slot)` | цена слота и хватает ли маны |
| `bool TryUseSlot(int slot)` | применить способность слота: тот же путь, что клавиша |
| `bool Enabled` | можно ли применять по Q/E |
| `bool IsSetUp` | `Setup` прошёл |

## Сигналы

- `AbilityTaken(string id, int times)` — способность взята, эффект уже применён.
- `ActiveSlotFilled(int slot, string id)` — применяемая встала в слот; после `AbilityTaken`.
- `ActiveUsed(int slot, string id)` — способность слота применена.

## Связи

- Модель для [[AbilitySlotsBar]] (значки Q/E) и, через [[RunController]], для [[AbilityChoiceScreen]] (счётчики «взято N из M»).
- Выбор в заходе: [[Выбор способности]].
- Тестовая сцена: [[AbilityTest]].
