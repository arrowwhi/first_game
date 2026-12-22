---
tags: [класс]
---

# HeroProfileBinder

Связка героя в заходе с профилем: характеристики, оружие и щит героя берутся из [[HeroProfile]] и пересчитываются на лету. Класс `Game.Items.HeroProfileBinder : Node`, файл `features/items/HeroProfileBinder.cs`. Своей сцены нет: узел `HeroProfileBinder` стоит в `app/main.tscn`, его подключает [[Main]]. Как работает целиком: [[Герой на профиле]].

Лежит в фиче предметов: видит героя (`player`) и [[ItemDatabaseDef]] (путь от предмета к `WeaponDef` и `ShieldDef`). Герой о связке не знает.

## Открытые члены

| Член | Что делает |
|---|---|
| `Setup(Hero hero, HeroProfile profile, ItemDatabaseDef database)` | подключает героя к профилю. Звать после `_Ready` героя. Повторный вызов отвязывает прежних героя и профиль. Вне дерева — связка начнёт работать при входе |

## Что делает при подключении

1. Создаёт [[HeroStatsMirror]] на `profile` и `hero.Stats.Block`: базы основных и модификаторы действующих предметов.
2. Ставит оружие обоих мест: предмет → `TryGetBaseDef` → `ItemBaseDef.Weapon` → `Hero.SetWeaponInSlot`, затем `Weapon.Damage = item.Damage`. У базы нет `WeaponDef` — ошибка в журнале, слот пуст.
3. Берёт в руки активное место профиля (`Hero.SwapWeapon`, если в нём есть оружие), затем пишет активное место по герою (`Equipment.SetActiveWeapon`).
4. Ставит щит: щит-предмет → `ItemBaseDef.Shield` → `Shield.SetDef`; нет предмета — `SetDef(null)`.

Дальше слушает `Equipment.SlotChanged` (места оружия и щита) и `Hero.WeaponsChanged` (смена оружия в руках → `SetActiveWeapon`). Пока связка сама меняет оружие героя, его `WeaponsChanged` активное место не трогает (флаг `_applying`).

## Отписка

`_ExitTree` и повторный `Setup` снимают подписки на профиль и героя и вызывают `HeroStatsMirror.Dispose()` (модификаторы предметов уходят с героя). Профиль живёт в автозагрузке дольше сцены, поэтому отписка обязательна. При повторном входе в дерево связка подключается заново.

## Связи

- Подключает [[Main]]. Меняет [[Hero]] (`SetWeaponInSlot`, `SwapWeapon`, `Stats`), [[Shield]] (`SetDef`), [[Weapon]] (`Damage`).
- Модель: [[HeroProfile]], [[Equipment]], [[HeroStatsMirror]]. Данные: [[ItemDatabaseDef]], [[ItemBaseDef]].
