extends RefCounted
## Мышь в проверочных сценариях.
##
## Интерфейс игры растягивается (`canvas_items` + `expand`, база 1152×648), и без окна тоже: стоит размеру
## корневого окна отличаться от базового, как координаты холста (`Camera3D.unproject_position`, прямоугольники
## `Control`) перестают совпадать с координатами окна, а событие мыши приходит в координатах окна. Если
## `root.size` не задан, окно без экрана маленькое (около 100×100). Поэтому позиция события мыши в сценарии
## переводится только через `to_window`, при любом размере окна, и при базовом тоже:
## `ev.position = Mouse.to_window(root, точка)`, `ev.global_position = ev.position`.

## Точка холста → точка окна.
static func to_window(root: Window, canvas_pos: Vector2) -> Vector2:
	return root.get_final_transform() * canvas_pos
