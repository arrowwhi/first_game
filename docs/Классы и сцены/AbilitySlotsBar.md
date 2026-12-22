---
tags: [класс, сцена]
---

# AbilitySlotsBar

Значки применяемых способностей Q и E в правом нижнем углу HUD. Класс `Game.Hud.AbilitySlotsBar` наследует `HBoxContainer`, файл `features/hud/AbilitySlotsBar.cs`, сцена `features/hud/ability_slots_bar.tscn`. В `hud_root.tscn` — узел `%AbilitySlotsBar` (якорь в правом нижнем углу, 316 × 64).

Один скрипт без отдельного презентера (`CLAUDE.md`, «Интерфейс», п. 6). Модель — [[RunAbilitiesController]], её только читает. Перезарядка и мана меняются каждый кадр, сигнала на это нет, поэтому картинка обновляется в `_Process`: два слота — это дёшево.

## Что видно в слоте

- буква клавиши (Q, E);
- название способности (`AbilityDef.DisplayName`), значок `Icon`, если задан; пустой слот подписан «пусто» и бледнее;
- цена в мане («20 маны»), итоговая — с усилениями цены ([[Усиления применяемых]]); не хватает маны — цена красная;
- перезарядка: затемнение сверху на долю оставшегося времени и остаток в секундах по центру.

## Открытые члены

- `Setup(RunAbilitiesController abilities)` — подключить. Без модели строка скрыта.
- Для проверок: `GetSlotName(slot)`, `ShowsNoMana(slot)`, `ShowsCooldown(slot)`.

## Сцена

Два одинаковых `Panel` (`SlotQ`, `SlotE`, 154 × 64) с детьми `KeyLabel`, `Icon`, `NameLabel`, `CostLabel`, `CooldownShade` (`ColorRect`, `anchor_bottom` = доля перезарядки), `CooldownLabel`. Скрипт находит детей слота путями вниз (`slot.GetNode("NameLabel")`). У всех узлов `mouse_filter = Ignore`.

## Связи

- Подключает: [[HudRoot]] (`SetupAbilities`), которому контроллер передаёт [[Main]] (`RunController.Abilities`) или [[AbilityTest]].
