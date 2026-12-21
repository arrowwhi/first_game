---
tags: [модель]
---

# SaveData

Сохранение профиля героя в виде простых данных для JSON. Класс `Game.Core.Save.SaveData`, файл `core/Save/SaveData.cs`; там же классы частей: `HeroSave`, `AllocatedSave`, `EquipmentSave`, `EquippedSave`, `ItemSave`, `AffixSave`.

Здесь только числа, строки, списки и словари. Предметы и бонусы ссылаются на данные по строковому Id (`CLAUDE.md`, «Данные», правила 4 и 7), перечисления хранятся числом, как в `.tres`. Собирает объект [[SaveMapper]]`.Capture`, в JSON и обратно переводит [[SaveSerializer]].

## Схема

| Поле JSON | Тип | Обязательно | Смысл |
|---|---|---|---|
| `version` | int | да | версия формата, сейчас `SaveData.CurrentVersion = 1` |
| `hero.level` | int | да | уровень героя |
| `hero.experience` | int | да | опыт внутри уровня, как `HeroLevel.Experience` |
| `hero.unspentPoints` | int | да | свободные очки |
| `hero.allocated` | список `{stat, points}` | нет | разложенные очки; `stat` — число [[StatId]] |
| `gold` | int | да | золото |
| `tiers` | объект `{"level_01": 3}` | нет | Id уровня → высшая открытая ступень |
| `equipment.slots` | список `{slot, item}` | нет | занятые места; `slot` — число [[EquipSlot]] |
| `equipment.activeWeapon` | int | нет | активное место для оружия, нет поля — `Weapon1` |
| `backpack` | список предметов | нет | рюкзак в порядке ячеек |

Предмет (`ItemSave`): `baseId` (Id [[ItemBaseSpec]]), `level`, `rarity` (число [[Rarity]]), `affixes` — список `{affixId, value}`. Числа базы (урон, броня) не хранятся: они считаются из базы и уровня. У бонуса хранится только Id и итоговое значение; характеристика и вид при загрузке берутся из [[AffixSpec]] по Id.

Пример:

```json
{
  "version": 1,
  "hero": {
    "level": 3, "experience": 10, "unspentPoints": 1,
    "allocated": [ { "stat": 1, "points": 3 }, { "stat": 4, "points": 2 } ]
  },
  "gold": 1234,
  "tiers": { "level_01": 3, "level_02": 2 },
  "equipment": {
    "slots": [ { "slot": 1, "item": { "baseId": "sword", "level": 3, "rarity": 3,
      "affixes": [ { "affixId": "strength", "value": 3.25 } ] } } ],
    "activeWeapon": 2
  },
  "backpack": [ { "baseId": "boots", "level": 1, "rarity": 1, "affixes": [] } ]
}
```

## Устройство

- Все поля допускают `null`: так видно, какого поля не было в файле. `FindMissingRequired()` возвращает путь первого отсутствующего обязательного поля (`"hero.level"`) или `null`. Отсутствующий необязательный список читается как пустой.
- Изменяемые классы с `{ get; set; }`: так их проще всего заполняет `System.Text.Json`. Логики внутри нет.

> [!warning] Черновик
> - Ключ разложенных очков хранится **числом** `StatId`, а не строкой имени: так же, как перечисления в `.tres`, и переименование члена перечисления сохранения не ломает.
> - Обязательны только `version`, `hero` с тремя числами и `gold`. Остальное при отсутствии пусто.
> - Версия одна. Миграций нет (`CLAUDE.md`, «Сознательно отложено»): более новая версия не читается, более старых пока нет.

Как устроены запись и загрузка целиком: [[Сохранение профиля]].
