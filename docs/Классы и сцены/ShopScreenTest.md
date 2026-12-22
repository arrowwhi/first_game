---
tags: [класс, сцена, интерфейс]
---

# ShopScreenTest

Тестовая сцена экрана магазина [[ShopScreen]]. Класс `Game.DevTools.ShopScreenTest` наследует `Control`, файлы `features/dev_tools/ShopScreenTest.cs` и `features/dev_tools/shop_screen_test.tscn`. В игру не входит.

```bash
godot-mono --path . res://features/dev_tools/shop_screen_test.tscn
```

## Что делает

1. Собирает свой [[HeroProfile]] из настоящих правил `data/progression/profile_rules.tres` ([[ProfileRulesDef]]): в них магазин на 6 товаров и цены из `price_rules.tres`.
2. Даёт `_startGold` (300) золота.
3. Кладёт в рюкзак по необычному предмету уровня `_itemLevel` (1) на каждую базу из `_backpackBases` (лук, кольчуга, кожаные сапоги, амулет, посох) и надевает обычные из `_equippedBases` (меч, железный шлем), чтобы подсказка показывала сравнение. Предметы собирает [[ItemGenerator]] на зерне `_seed` (2026) из `data/items/item_database.tres` ([[ItemDatabaseDef]]).
4. Ассортимент нового профиля пуст, поэтому сцена сразу заполняет его — так же, как лагерь при входе: `profile.RestockShop(new ShopStockSource(db.BaseSpecs(), db.AffixesFor), rng)` ([[ShopStockSource]]). Открыта только ступень 1, поэтому товары уровня 1.
5. Вызывает `ShopScreen.Setup(profile, new ItemDatabaseTexts(db, profileRules.Classes))` и подписывается на `ItemBought` и `ItemSold`: вместо сохранения пишет строку состояния.

Внизу кнопки «Обновить ассортимент» (как лагерь после захода; тот же `Random`, поэтому каждый раз новый ассортимент) и «Дать золото +500» (`_goldStep`) и строка состояния.

Автозагрузку [[Session]] сцена не читает и ничего не сохраняет: профиль живёт только в ней. Сама `Session` при запуске любой сцены всё равно стартует и читает `user://save.json`, если он есть; это её поведение.

## Для проверок скриптом

`Screen`, `GoldAmount`, `BackpackCount`, `BackpackCapacity`, `StockCount`, `StockPrint` и `BackpackPrint` (отпечатки «база/уровень/редкость[бонусы]» через «;»), `StockItemPrint(i)`, `BoughtCount`, `SoldCount`, `LastBoughtPrice`, `LastSoldPrice`, `Restock()`, `GiveGold()`. Без кнопок, только для проверок: `SpendGoldDownTo(amount)` (оставить не больше `amount` золота) и `FillBackpack()` (заполнить рюкзак), `AddForeignEquipmentCell(slot)` (ставит рядом с экраном «чужую» ячейку с надетым предметом и адресом экрана экипировки `(0, slot)` — для проверки, что экран отклоняет чужое перетаскивание), `EquippedPrint(slot)` (отпечаток надетого). Свойство `Profile` (объект Core) из GDScript не видно.

Лежит в `dev_tools/`: ей нужны ресурсы предметов (`features/items/`) и экран лагеря (`features/camp/`), как [[StatsScreenTest]].
