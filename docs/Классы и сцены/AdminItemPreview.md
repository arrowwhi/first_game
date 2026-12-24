---
tags: [класс, сцена, интерфейс, отладка]
---

# AdminItemPreview

Превью предмета в админке: ячейка [[ItemCell]], выбор уровня предмета (1…10) и подсказка [[ItemTooltip]], встроенная в раскладку (`top_level = false`). Класс `Game.DevTools.AdminItemPreview : VBoxContainer`, файлы `features/dev_tools/admin/widgets/AdminItemPreview.cs` и `admin_item_preview.tscn`.

Экземпляр предмета собирает модель ([[AdminData]], `PreviewItem`) из копий админки, то есть с несохранёнными правками; если запись Core не строится, вместо предмета — текст причины. Смена уровня — сигнал `LevelChanged`. Для проверок: `ItemName`, `Cell`, `Level`.

Связи: [[DataAdminScreen]], [[Админка данных]].
