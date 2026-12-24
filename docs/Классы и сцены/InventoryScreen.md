---
tags: [класс, сцена, интерфейс]
---

# InventoryScreen

Экран экипировки и рюкзака в лагере: семь мест снаряжения, рюкзак, итоговые характеристики героя, золото, подсказка со сравнением и строка состояния. Класс `Game.Camp.InventoryScreen` наследует `Control`, файлы `features/camp/inventory/InventoryScreen.cs` и `features/camp/inventory/inventory_screen.tscn`. Как работают действия игрока: [[Экран экипировки и рюкзака]].

Пространство имён — `Game.Camp`: подпапка `inventory/` своего сегмента не добавляет (`CLAUDE.md`, «Имена», п. 3). Класса `Camp` нет, иначе ошибка CS0118.

По правилам интерфейса из `CLAUDE.md` (MVP) скрипт — презентер. Модель — [[HeroProfile]]: [[Equipment]], [[Backpack]], [[StatBlock]], [[Wallet]]. Вид — общие виджеты ([[ItemCell]], [[ItemTooltip]], [[StatRow]], [[TitledPanel]], [[GoldLabel]]). Модель экран меняет только вызовами Core и перерисовывается по её событиям.

## Контракт

```csharp
public partial class InventoryScreen : Control
{
    public const int EquipmentContainer = 0;
    public const int BackpackContainer = 1;

    [Signal] public delegate void EquipmentChangedEventHandler();
    [Signal] public delegate void BackpackChangedEventHandler();

    public void Setup(HeroProfile profile, IItemTextSource? texts);
}
```

- **`Setup(profile, texts)`** — профиль героя и поставщик названий и значков предметов ([[IItemTextSource]], в игре `new ItemDatabaseTexts(database, classes)`; значки ячеек — `texts.Icon(item)`, [[Иконки предметов]]). Можно звать до добавления в дерево и после, в том числе повторно с другим профилем (новая игра, загрузка): от прежнего экран отпишется. Сам экран модель не создаёт.
- **`EquipmentChanged`** — игрок поменял экипировку: надел, снял, переложил оружие. Тому, кто ставит экран: пересчитать героя, сохранить.
- **`BackpackChanged`** — игрок поменял содержимое или порядок рюкзака. Тому, кто ставит экран: сохранить.
- Каждый сигнал приходит **не больше одного раза на действие игрока**: обмен оружия даёт два `SlotChanged` в Core, но один `EquipmentChanged`; обмен рюкзак ↔ снаряжение даёт по одному каждого. Отказ сигналов не даёт. Изменения модели не через экран (кнопка магазина, загрузка) перерисовывают экран, но сигналов наружу не дают: о них знает тот, кто их сделал.
- Чего экран **не делает**: не читает автозагрузку `Session`, не сохраняет, не считает цены и не продаёт (это экран магазина), не переключает активное оружие (только показывает его отметкой «в руках»).

Класс героя (шаг 13, [[Классы героя]]): у класса без щита ([[HeroClassSpec]]) ячейка щита выключена (`Disabled`, а не скрыта: раскладка та же у всех классов). Чужое оружие и щит без слота не надеваются: причину даёт Core (`Equipment.CheckEquip`, [[EquipRefusal]]), экран пишет её строкой состояния. Подсказке экран передаёт класс героя (`ItemTooltip.HeroClass`): строка класса предмета чужого класса выделена цветом. По событию Core `HeroProfile.ClassChanged` (смена класса в лагере) экран перерисовывается целиком. Рюкзак после загрузки старого сохранения может быть больше вместимости ([[SaveWarning]] `BackpackOverflow`): ячеек тогда создаётся по числу предметов, и все они видны.

Профиль живёт дольше экрана, поэтому подписки на события Core снимаются в `_ExitTree` и восстанавливаются в `_EnterTree`, как у [[HudRoot]].

## Дерево узлов

```
InventoryScreen (Control, тема ui_theme.tres, mouse_filter = Ignore)
├─ Margin (MarginContainer, отступы 16)
│  └─ Columns (HBoxContainer)
│     ├─ EquipmentPanel (TitledPanel «Снаряжение»)
│     │  └─ Slots
│     │     ├─ Weapons: Weapon1 (Cell + Mark «в руках»), Weapon2 (Cell + Mark), ShieldCell
│     │     └─ Armor: HelmetCell, ChestCell, BootsCell, AmuletCell
│     ├─ StatsPanel (TitledPanel «Характеристики»)
│     │  └─ Stats (VBoxContainer: StatRow создаются в коде)
│     └─ BackpackPanel (TitledPanel «Рюкзак»)
│        └─ Box
│           ├─ BackpackGrid (GridContainer, 5 столбцов: ячейки создаются в коде по вместимости)
│           ├─ InfoRow: Count (шаблон «Занято: {0} из {1}»), Gold (GoldLabel)
│           └─ Status (строка состояния)
└─ Tooltip (ItemTooltip, поверх всего)
```

Ссылки на узлы — `[Export]`-поля, ячейки снаряжения стоят в сцене, ячейки рюкзака создаются из `item_cell.tscn` по `Backpack.Capacity` (меняется, если новый профиль с другой вместимостью). Отметка «в руках» гасится прозрачностью, а не `Visible`: раскладка не прыгает при смене активного места.

## Тексты

Все тексты лежат в `.tscn`. Надписи — как обычно, шаблон «Занято: {0} из {1}» — текстом метки (как у [[HudRoot]]). Тексты строки состояния — `[Export]`-строки группы «Тексты» со значениями в `.tscn`: `_itemFormat` («{0} ({1}, ур. {2})»), `_equippedFormat`, `_replacedFormat`, `_unequippedFormat`, `_weaponMovedFormat`, `_weaponsSwappedText`, `_backpackSwappedText`, `_backpackMovedFormat`, `_alreadyLastFormat`, `_wrongSlotFormat`, `_backpackFullText`, `_refusedText`, а с шага 13 `_wrongClassFormat` («Не тот класс: {0} — для класса {1}.», `{0}` — предмет, `{1}` — класс предмета) и `_noShieldSlotFormat` («У класса {0} нет щита.»). Названия мест и характеристик — из [[ItemTextFormat]].

## Панель характеристик

[[StatRow]] на основные характеристики и на то, что меняют предметы: Сила, Ловкость, Интеллект, Выносливость, Здоровье, Мана, Броня, Скорость бега, Скорость атаки, Шанс крита, Урон ближнего, дальнего боя и магии, Прочность щита. Строка, не нужная классу героя, скрыта (`Visible = false`; [[ClassStatRelevance]]): у лучника и мага нет слота щита — нет и прочности щита; после смены класса видимость ставится заново. Значение — итог `profile.Stats.Get(stat)` в записи [[ItemTextFormat]] `StatTotal`. Модификаторы надетых предметов на этот же [[StatBlock]] вешает [[Equipment]] (так устроен [[HeroProfile]]), поэтому строки обновляются по `StatBlock.Changed` сами, без пересчёта в экране. Только показ.

## Для проверок скриптом

`CellAt(Vector2I)`, `StatRowFor(StatId)` (строка есть и у скрытой характеристики, смотреть `visible`), `ShowTooltipFor(Vector2I)`, `ComparisonSlot(ItemInstance)` (из C#; до `Setup` — `null`), `StatusText`, `MarkedActiveWeapon` (число [[EquipSlot]] под отметкой «в руках», 0 — нет), `BackpackCountText`. Тестовая сцена: [[InventoryScreenTest]].

## Где стоит

Вкладка «Снаряжение» лагеря [[CampScreen]]: профиль из [[Session]] приходит через `Setup`, по `EquipmentChanged` и `BackpackChanged` лагерь сохраняет игру. Отдельно экран проверяется в тестовой сцене [[InventoryScreenTest]].
