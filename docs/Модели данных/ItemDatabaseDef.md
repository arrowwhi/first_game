---
tags: [модель, ресурс]
---

# ItemDatabaseDef

Все данные предметов одним явным списком: базы и наборы бонусов по слотам. Класс ресурса `Game.Items.ItemDatabaseDef : Resource`, файл `features/items/ItemDatabaseDef.cs`, помечен `[GlobalClass]`. Экземпляр — `data/items/item_database.tres` (`Id = item_database`). Шаг 9.

Наборы заданы ресурсом-списком, а не сканированием папки (`CLAUDE.md`, «Данные», правило 5): что входит в игру, видно в одном файле.

## Поля

| Поле | Тип | Смысл |
|---|---|---|
| `Id` | `string` | имя файла без `.tres` |
| `Bases` | `Array<`[[ItemBaseDef]]`>` | все базы; Id не повторяются |
| `MeleeWeaponAffixes`, `RangedWeaponAffixes`, `MagicWeaponAffixes` | `Array<`[[AffixDef]]`>` | наборы оружия, по одному на [[WeaponType]] |
| `ShieldAffixes`, `HelmetAffixes`, `ChestAffixes`, `BootsAffixes`, `AmuletAffixes` | `Array<AffixDef>` | наборы остальных слотов |
| `NamedItems` | `Array<`[[NamedItemDef]]`>` | именные предметы (группа «Именные предметы»), шаг 11; база каждого должна стоять в `Bases` |

У оружия свой набор на каждый тип, потому что бонус «урон» из `DESIGN.md` (6.3) — это усиление своего типа: `MeleePower`, `RangedPower` или `MagicPower`. Один [[AffixDef]] может стоять в нескольких наборах.

## Методы

| Метод | Что возвращает |
|---|---|
| `BaseSpecs()` | записи [[ItemBaseSpec]] всех баз в порядке `Bases` |
| `AffixesFor(ItemBaseSpec)` | набор [[AffixSpec]] для слота базы, у оружия — для её типа; для генератора ([[ItemGenerator]]) |
| `BuildCatalog()` | [[IItemCatalog]] (`ItemCatalog`) для загрузки сохранения: все базы, все бонусы из всех наборов и из именных, каждый ресурс один раз, и все именные |
| `TryGetBaseDef(string id, out ItemBaseDef def)` | ресурс базы по Id (`item.Base.Id`): путь от предмета к его [[WeaponDef]] или [[ShieldDef]]. Нужен, потому что по записи [[ItemBaseSpec]] `staff` и `meteor_staff` не различить: у обоих тип `Magic` |
| `NamedSpecs()` | записи [[NamedItemSpec]] всех именных; база — та же запись [[ItemBaseSpec]], что в `BaseSpecs()` (поиск по ссылке на ресурс). База не из `Bases` — `InvalidOperationException` |
| `TryGetNamedDef(string id, out NamedItemDef def)` | ресурс именного по `item.NamedId`: откуда взять `DisplayName` |
| `IconForWeapon(WeaponDef weapon)` | значок оружия для строки слотов HUD ([[WeaponSlotsBar]]): `Icon` первой базы, у которой `Weapon` с тем же Id; нет такой — `null` |
| `IconFor(ItemInstance item)` | значок предмета для интерфейса: `Icon` именного, если задан, иначе `Icon` базы по `item.Base.Id`; ничего не нашлось — `null`. Его зовёт `ItemDatabaseTexts.Icon` ([[IItemTextSource]], [[Иконки предметов]]) и [[LootController]] для сигнала `ItemPicked` |
| `NamedAffixDefs()` | ресурсы бонусов всех именных; для текстов и проверки |
| `AllPools()` | все восемь наборов с подписью (`Weapon/Melee`, `Boots`…), даже те, у которых пока нет базы; для проверочной сцены |

Записи строятся при первом обращении и дальше берутся из кеша (обычные поля C# без `[Export]`): во время игры ресурс только читается. Одна запись на один ресурс бонуса, даже если он стоит в нескольких наборах. Ошибки данных — исключения: пустой элемент массива — `InvalidOperationException` с путём ресурса, неверные поля — исключение конструктора записи, два разных ресурса с одним Id — `ArgumentException` из `ItemCatalog`.

## Наборы в `item_database.tres`

Черновик из `DESIGN.md` (6.3), где он молчит, — решение этой ветки. В каждом наборе не меньше трёх бонусов, чтобы у эпического предмета (3 бонуса) был выбор хотя бы из трёх.

| Набор | Бонусы ([[AffixDef]]) |
|---|---|
| оружие ближнего боя | `melee_power`, `crit_chance`, `attack_speed`, `strength` |
| дальнобойное | `ranged_power`, `crit_chance`, `attack_speed`, `agility` |
| магическое | `magic_power`, `crit_chance`, `attack_speed`, `intelligence` |
| щит | `max_health`, `armor`, `strength` |
| шлем | `max_health`, `armor`, `intelligence` |
| нагрудник | `max_health`, `armor`, `endurance` |
| сапоги | `move_speed`, `agility`, `max_health` |
| амулет | `max_mana`, `intelligence`, `strength`, `agility`, `endurance` |

Сверх черновика `DESIGN.md`: у оружия четвёртый бонус — основная своего типа; у сапог третий — `max_health`; у амулета все четыре основные. Базы: `sword`, `axe`, `bow`, `crossbow`, `staff`, `meteor_staff`, `wooden_shield`, `iron_helmet`, `chainmail`, `leather_boots`, `amulet` ([[ItemBaseDef]]); `axe` и `crossbow` — с шага 13. Топор берёт набор ближнего боя, арбалет — дальнобойный: набор выбирается по типу оружия.

Именные (`data/items/named/`, шесть штук) и их бонус `mana_regen`, которого нет ни в одном наборе: [[Именные предметы]].

Проверяется сценой [[ItemDataCheck]].

## Связи

- Базы и бонусы: [[ItemBaseDef]], [[AffixDef]]. Выбор базы для выпавшего предмета: [[LootRoller]]. Как работает: [[Генерация предметов]], [[Добыча с монстров]].
- Справочник загрузки: [[IItemCatalog]], [[SaveMapper]].
