extends RefCounted
## Мышь в проверочных сценариях.
##
## Интерфейс игры растягивается (`canvas_items` + `expand`, база 1152×648), и без окна тоже: стоит размеру
## корневого окна отличаться от базового, как координаты холста (`Camera3D.unproject_position`, прямоугольники
## `Control`) перестают совпадать с координатами окна, а событие мыши приходит в координатах окна. Если
## `root.size` не задан, окно без экрана маленькое (около 100×100). Поэтому событие мыши сценарий строит только через эти функции:
## позиция переводится из холста в окно через `root.get_final_transform()` при любом размере окна.

## Точка холста → точка окна.
static func to_window(root: Window, canvas_pos: Vector2) -> Vector2:
	return root.get_final_transform() * canvas_pos

## Событие движения мыши в точку холста.
static func motion(root: Window, canvas_pos: Vector2) -> InputEventMouseMotion:
	var e := InputEventMouseMotion.new()
	e.position = to_window(root, canvas_pos)
	e.global_position = e.position
	return e

## Событие кнопки мыши в точке холста. Маска кнопок ставится при нажатии и снимается при отпускании.
static func button(root: Window, canvas_pos: Vector2, index: MouseButton, pressed: bool, double_click := false) -> InputEventMouseButton:
	var e := InputEventMouseButton.new()
	e.button_index = index
	e.pressed = pressed
	e.double_click = double_click
	if pressed:
		e.button_mask = 1 << (index - 1)
	e.position = to_window(root, canvas_pos)
	e.global_position = e.position
	return e
