---
tags: [класс, сцена, интерфейс, отладка]
---

# DataAdminScreen

Экран админки данных: вкладки «Предметы», «Способности», «Враги», карточка выбранного ресурса, превью, кнопки «Сохранить», «Отменить», «Создать копию», «Назад». Класс `Game.DevTools.DataAdminScreen : Control`, файлы `features/dev_tools/admin/DataAdminScreen.cs` и `features/dev_tools/admin/data_admin_screen.tscn`. Как работает админка целиком — [[Админка данных]].

Презентер по MVP (`CLAUDE.md`, «Интерфейс»): модель — [[AdminData]], вид — сцена и виджеты из `admin/widgets/`. Виджеты только показывают и сообщают сигналами; модель меняет этот скрипт, а по её событию `AdminData.Changed` перерисовывает список, заголовок, превью и кнопки.

Открывает экран автозагрузка [[SceneRouter]] (`GoToDataAdmin()`, только в отладочной сборке). Сам экран автозагрузки не читает: уход в меню — сигнал `MenuRequested`, на него подписан роутер.

## Дерево сцены

```
DataAdminScreen (Control, тема ui_theme.tres)
├─ Background (ColorRect)
├─ Margin → Box (VBoxContainer)
│  ├─ Header: Title «Админка данных», WriteHint (почему запись выключена), Back «Назад»
│  ├─ ApplyNotice (Label): когда подействует записанное — после перезапуска (предметы, добыча)
│  │  и/или со следующего захода (враги, способности); копится до выхода из админки
│  ├─ Split (HSplitContainer)
│  │  ├─ Tabs (TabContainer): Items, Abilities, Enemies — три AdminList
│  │  └─ Right: EntryTitle, EntryInfo (вид · путь · «изменено»), Notes (пометки),
│  │     Actions: Save, Revert, Copy; Body (HSplitContainer):
│  │       CardScroll → Card (AdminCard)
│  │       PreviewScroll → Preview: Title, AdminItemPreview, AbilityCard, AdminEnemyPreview
│  └─ StatusScroll → Status (результат записи, ошибки проверки)
└─ AdminCopyDialog (окно нового Id, скрыто)
```

Тексты кнопок и сообщений — `[Export]`-строки сцены (группа «Тексты»). Узлы — `[Export]` (группа «Узлы»).

## Клавиатура и мышь

Фокус при входе — поле поиска первой вкладки, Tab ходит по списку, карточке и кнопкам, Enter подтверждает поле, Esc — «Назад» (окно копии закрывает себя само раньше экрана). Строки с числами с плавающей точкой — `LineEdit`, а не `SpinBox`: тот округлил бы значение до шага.

Кнопка «Сохранить» и подтверждение окна копии сначала пишут в строку состояния «Проверка данных…» и ждут два `process_frame` (кадр с надписью успевает нарисоваться), потом идёт синхронная проверка и запись: с предметами она занимает секунды. Повторное нажатие в это время ничего не делает. Методы `SaveAll()` и `RequestCopy(id)` для проверок скриптом работают сразу, без этого кадра.

«Создать копию» выключена, пока у любого ресурса есть несохранённые правки; подсказка кнопки — «сначала сохраните или отмените правки».

## Для проверок скриптом

`ApplyNoticeText`, `EntryIds(tab)`, `Select(tab, id)`, `FieldDescriptions()`, `EditField(property, value)`, `IsDirty`, `NotesOf`, `ResourceOf`, `SaveAll()`, `Resave(tab, id)`, `ResaveAll()`, `RequestCopy(id)`, `StatusText`, `CanWrite`, кнопки и виджеты. Номер вкладки: 0 — предметы, 1 — способности, 2 — враги (`AdminTab`).

## Связи

- [[Админка данных]], [[AdminData]], [[AdminList]], [[AdminCard]], [[AdminItemPreview]], [[AdminEnemyPreview]], [[AdminCopyDialog]], [[AbilityCard]].
- [[SceneRouter]], [[MainMenu]].
