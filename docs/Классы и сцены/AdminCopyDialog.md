---
tags: [класс, сцена, интерфейс, отладка]
---

# AdminCopyDialog

Окно «Создать копию» админки: затемнение, [[TitledPanel]] с подсказкой, поле нового Id (предлагается `<id>_copy`), текст ошибки, кнопки «Создать» и «Отмена». Класс `Game.DevTools.AdminCopyDialog : Control`, файлы `features/dev_tools/admin/widgets/AdminCopyDialog.cs` и `admin_copy_dialog.tscn`.

Виджет: Id не проверяет и копию не создаёт, только сигналы `Confirmed(id)` (Enter, «Создать») и `Cancelled` («Отмена», Esc). Ошибку показывает экран (`ShowError`). Стоит в сцене после остального экрана, поэтому Esc получает первым.

Связи: [[DataAdminScreen]], [[DataId]], [[Админка данных]].
