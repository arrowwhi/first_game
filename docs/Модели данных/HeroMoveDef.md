---
tags: [модель, ресурс]
---

# HeroMoveDef

Приём героя на ПКМ (шаг 13, [[Приёмы на ПКМ]]): общий предок ресурсов приёмов. Класс `Game.Shared.HeroMoveDef : Resource` (`[GlobalClass]`), файл `shared/moves/HeroMoveDef.cs`. Сам по себе не используется: [[HeroClassDef]] ссылается на наследника полем `SecondaryMove`.

| Поле | Смысл |
|---|---|
| `Id` | имя файла без расширения |
| `DisplayName` | название для интерфейса («Перекат») |

`Title` — `DisplayName`, а если он пуст, то `Id`.

| Наследник | Файл | Что включает у героя |
|---|---|---|
| [[ShieldBlockMoveDef]] | `data/moves/shield_block.tres` | щит [[Shield]] |
| [[DodgeRollMoveDef]] | `data/moves/dodge_roll.tres` | перекат [[DodgeRoll]] |
| [[BarrierMoveDef]] | `data/moves/barrier.tres` | барьер [[Barrier]] |

Какой узел включить, [[Hero]] решает по типу ресурса (`Hero.SetupMove`), а не по номеру класса. Новый вид приёма — новый наследник и свой узел у героя.

Лежит в `shared/`, а не в `features/player/`: на него ссылается `HeroClassDef` из `shared/`, а `shared/` фичу героя не видит (`CLAUDE.md`, правило зависимостей 2). Подпапка `shared/moves/` своего сегмента в пространство имён не добавляет (`Game.Shared`).
