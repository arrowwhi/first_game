---
tags: [класс, сцена]
---

# AbilityCard

Карточка способности на экране выбора. Класс `Game.Hud.AbilityCard` наследует `Button`, файл `features/hud/AbilityCard.cs`, сцена `features/hud/ability_card.tscn` (260 × 220).

Виджет (`CLAUDE.md`, «Интерфейс», п. 3): только показывает и сообщает о выборе сигналом. Модель не меняет.

- `Display(AbilityDef def, int times)` — показать способность: название, вид (пассивная, применяемая, усиление), описание и «Взято N из M». При пределе 1 строка «взято» скрыта. Ресурс только читается. Метод не называется `Show`: это имя уже есть у `CanvasItem`.
- Сигнал `Clicked(string id)` — по `Pressed` кнопки: щелчок мышью или `ui_accept` в фокусе.
- Для проверок: `AbilityId`, `Title`, `TakenText`.

Дети (`Content/TitleLabel`, `KindLabel`, `DescriptionLabel`, `TakenLabel`) лежат в `VBoxContainer` с `mouse_filter = Ignore`: щелчок по тексту нажимает кнопку.

## Связи

- Стоит три раза в [[AbilityChoiceScreen]], он и слушает `Clicked`.
