---
tags: [модель, ресурс]
---

# AbilityDef

Описание способности: что показать на карточке и что нужно правилам выбора. Класс ресурса `Game.Abilities.AbilityDef : Resource`, файл `features/abilities/AbilityDef.cs`, помечен `[GlobalClass]`. Экземпляры лежат в `data/abilities/`, набор собирает [[AbilityPoolDef]]. Во время игры только читается.

В Core уходит через `ToSpec()` как [[AbilitySpec]]. Числа эффекта лежат в наследнике: [[StatModifierAbilityDef]], [[FireballDef]], [[SplitArrowDef]], [[HealOnKillDef]]. Поведение — в объекте эффекта ([[AbilityEffect]]), который наследник создаёт на заход:

```csharp
public virtual AbilityEffect? CreateEffect() => null;
```

`virtual` — как в C++: наследник подменяет реализацию (`FireballDef` возвращает `FireballEffect`), а [[RunAbilitiesController]] зовёт метод через `AbilityDef` и получает нужный эффект без ветвлений по типу. `null` — у способности нет эффекта, она берётся без действия. Применяемая обязана вернуть [[ActiveAbilityEffect]]. Сам ресурс состояния захода не хранит и не меняется ([[Схема способностей]]). Класс не абстрактный: Godot должен уметь создать `AbilityDef` сам.

## Поля

| Поле | Тип | По умолчанию | Смысл |
|---|---|---|---|
| `Id` | строка | `""` | имя файла без `.tres`; после появления сохранений не меняется |
| `DisplayName` | строка | `""` | название на карточке и в слоте HUD |
| `Description` | строка | `""` | описание на карточке |
| `Kind` | `AbilityKind` | 1 | пассивная (1), применяемая (2), усиление (3); в `.tres` числом |
| `Weapon` | `int` | 0 | привязка к оружию числом [[WeaponType]]: 1 — ближний бой, 2 — дальнобойное, 3 — магическое; 0 — общая |
| `MaxTakes` | `int` | 1 | сколько раз можно взять за заход; у применяемой ровно 1 |
| `Weight` | `float` | 1 | вес в предложении |
| `Upgrades` | строка | `""` | только у усиления: `Id` улучшаемой применяемой; пусто — `null` в `AbilitySpec` |
| `Icon` | `Texture2D?` | нет | значок для карточки и слота; можно не задавать |

`Weapon` — `int`, а не `WeaponType?`: Godot не экспортирует перечисление, которого может не быть. Поэтому «нет привязки» — отдельное число 0, которого в `WeaponType` нет (там числа с 1). В инспекторе поле — выпадающий список. Свойство `WeaponTypeOrNull` переводит его в `WeaponType?` (как `std::optional<WeaponType>`).

`ToSpec()` бросает исключение конструктора [[AbilitySpec]] на неверных данных; [[AbilityPoolDef]] пропускает пустые элементы.

## Экземпляры

Все в `data/abilities/`, набор — `ability_pool.tres`. Числа эффектов — в заметках классов и в [[Выбор способности]].

| Файл | Класс | Вид | Оружие | `MaxTakes` | `Weight` |
|---|---|---|---|---|---|
| `fireball.tres` | [[FireballDef]] | применяемая | общая | 1 | 1 |
| `crit_chance.tres` | [[StatModifierAbilityDef]] | пассивная | общая | 3 | 1 |
| `split_arrow.tres` | [[SplitArrowDef]] | пассивная | дальнобойное | 1 | 1 |
| `attack_speed.tres` | [[StatModifierAbilityDef]] | пассивная | общая | 3 | 1 |
| `max_health.tres` | [[StatModifierAbilityDef]] | пассивная | общая | 3 | 1 |
| `move_speed.tres` | [[StatModifierAbilityDef]] | пассивная | общая | 3 | 1 |
| `armor.tres` | [[StatModifierAbilityDef]] | пассивная | общая | 3 | 1 |
| `mana_regen.tres` | [[StatModifierAbilityDef]] | пассивная | общая | 3 | 1 |
| `heal_on_kill.tres` | [[HealOnKillDef]] | пассивная | общая | 3 | 1 |
| `extra_life.tres` | [[StatModifierAbilityDef]] | пассивная (редкая) | общая | 2 | 0,2 |

Огненный шар общий, а не магический: иначе без посоха он не выпал бы перед первой волной (черновое решение).

## Связи

- Набор: [[AbilityPoolDef]]. Запись для Core: [[AbilitySpec]].
- Как выбирается: [[Выбор способности]].
- Общий список моделей: [[Модели данных]].
