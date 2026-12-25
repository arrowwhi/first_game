---
tags: [класс, сцена, интерфейс, отладка]
---

# AdminEnemyPreview

Превью врага в админке: `SubViewportContainer` со своим миром (`own_world_3d`), светом, окружением и камерой; модель медленно поворачивается и играет первый клип с «Idle» в имени. Класс `Game.DevTools.AdminEnemyPreview : VBoxContainer`, файлы `features/dev_tools/admin/widgets/AdminEnemyPreview.cs` и `admin_enemy_preview.tscn`.

Модель — узел `Model` сцены врага из волн уровня: [[DataAdminScreen]] создаёт сцену вне дерева (её `_Ready` не вызывается, ИИ и физика не запускаются), вынимает `Model`, остальное удаляет и отдаёт модель сюда (`ShowModel`). Камера ставится по высоте модели. У копии врага, которой нет в волнах, модели нет — только подпись. Тем же виджетом показана модель класса героя: сцена `HeroClassDef.Model` целиком ([[HeroModel]]). Для проверок: `ModelName`, `PlayingClip`.

Связи: [[Админка данных]], [[Модели KayKit]].
