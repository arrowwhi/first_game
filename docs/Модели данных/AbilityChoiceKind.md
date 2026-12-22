---
tags: [модель]
---

# AbilityChoiceKind

Какой выбор способности идёт в перерыве захода. Перечисление `Game.Run.AbilityChoiceKind`, файл `features/run/AbilityChoiceKind.cs`, с явными числами.

| Значение | Число | Смысл |
|---|---|---|
| `None` | 0 | выбора нет |
| `Active` | 1 | выбор применяемой (на Q/E): `RollActiveOffer` |
| `Regular` | 2 | обычный выбор после волны: пассивные и усиления, `RollRegularOffer` |

Числом приходит в сигнале `RunController.AbilityChoiceRequested(int kind)`. Текущее значение — свойство `RunController.ChoiceKind`. Живёт в слое Godot, а не в Core: в данных и сохранениях не хранится, это состояние потока захода.

Связи: [[RunController]], [[Выбор способности]], [[AbilityChoiceScreen]].
