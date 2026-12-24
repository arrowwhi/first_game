---
tags: [класс, сцена, интерфейс, отладка]
---

# AdminList

Список ресурсов одной вкладки админки: поле поиска (по названию и Id, без учёта регистра), фильтр вида (`OptionButton`, пункт 0 — «Все») и `ItemList`. Класс `Game.DevTools.AdminList : VBoxContainer`, файлы `features/dev_tools/admin/widgets/AdminList.cs` и `admin_list.tscn`.

Виджет ([[DataAdminScreen]] — презентер): строки `AdminRow(Key, Text, Kind, Search)` получает от экрана через `ShowRows`, фильтрует только показ, о выборе строки сообщает сигналом `RowSelected(key)`; ключ — путь файла ресурса. Для проверок: `ShownKeys`, `Search`, `KindFilter`.

Связи: [[Админка данных]].
