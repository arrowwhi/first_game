extends RefCounted
## Список классов лагеря (`CampScreen.ClassSelect`) в проверочных сценариях: у `OptionButton` id пункта — только число,
## поэтому Id класса лежит в метаданных пункта.

## Номер пункта класса; -1 — такого класса в списке нет.
static func index_of(select: OptionButton, class_id: String) -> int:
	for i in select.item_count:
		if select.get_item_metadata(i) == class_id:
			return i
	return -1

## Id выбранного класса; пусто — ничего не выбрано.
static func selected(select: OptionButton) -> String:
	return "" if select.selected < 0 else String(select.get_item_metadata(select.selected))
