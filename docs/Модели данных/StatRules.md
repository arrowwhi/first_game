---
tags: [модель]
---

# StatRules

Данные о том, как производные характеристики считаются из основных. Класс `Game.Core.Stats.StatRules`, файл `core/Stats/StatRules.cs`.

Логика принимает правила как данные: [[StatBlock]] создаётся с ними, числа в формулы не зашиты.

## DerivedStatRule

Правило одной производной, запись в том же файле:

```csharp
public sealed record DerivedStatRule(float Base, StatId? Primary = null, float PerPoint = 0f);
```

База производной = `Base + PerPoint × итог Primary`. Без `Primary` база постоянна. `StatId?` — значение, которого может не быть, как `std::optional<StatId>`.

## Что в нём

| Член | Что делает |
|---|---|
| `StatRules(IReadOnlyDictionary<StatId, DerivedStatRule>)` | правила по производным; словарь копируется |
| `For(derived)` | правило производной; для не указанной — база 0 без связи |
| `DerivedFrom(primary)` | производные, которые растут от этой основной (`Primary` — она, `PerPoint > 0`), в порядке [[StatId]]. Для основной без связей и для производной — пустой список. Читает подсказка вкладки «Характеристики» в лагере ([[CampScreen]], [[Подсказки новичку]]) |
| `Default` | черновые правила, см. ниже; игра их не читает |

Конструктор бросает `ArgumentException`, если ключ — основная характеристика или `Primary` указывает не на основную.

## Связи по умолчанию

Связи взяты из таблицы `DESIGN.md`, раздел 6.1.

| Основная | Производные |
|---|---|
| Сила | `MeleePower`, `ShieldDurability` |
| Ловкость | `RangedPower`, `AttackSpeed` |
| Интеллект | `MagicPower`, `MaxMana`, `ManaRegen`, `BarrierCapacity` |
| Выносливость | `MaxHealth`, `HealthRegen` |

`Armor`, `MoveSpeed`, `CritChance`, `ExtraLives` имеют только базу.

## Default: черновые числа

> [!warning] Черновик
> Числа баланса не выбраны. Эти значения нужны только для того, чтобы игра работала до настройки баланса.

| Производная | Base | За единицу основной |
|---|---|---|
| `MaxHealth` | 100 | +10 за Выносливость |
| `HealthRegen` | 0 | +0,2 за Выносливость |
| `MaxMana` | 50 | +5 за Интеллект |
| `ManaRegen` | 1 | +0,1 за Интеллект |
| `MagicPower` | 0 | +0,02 за Интеллект |
| `BarrierCapacity` | 0 | +2 за Интеллект (в `hero_stat_rules.tres` база 30) |
| `MeleePower` | 0 | +0,02 за Силу |
| `ShieldDurability` | 0 | +2 за Силу |
| `RangedPower` | 0 | +0,02 за Ловкость |
| `AttackSpeed` | 1 | +0,01 за Ловкость |
| `Armor` | 0 | — |
| `MoveSpeed` | 6 | — |
| `CritChance` | 0,05 | — |
| `ExtraLives` | 0 | — |

> [!note] Игра `Default` не читает
> С шага 4 правила приходят из ресурсов [[StatRulesDef]] (`data/stats/hero_stat_rules.tres`, `enemy_stat_rules.tres`) через `ToSpec()`, как требует правило «Данные» 2 из `CLAUDE.md`. Числа `hero_stat_rules` совпадают с `Default`. Свойство осталось в Core только для тестов; игровой код к нему не обращается.

## Откуда берутся в игре

Из ресурса [[StatRulesDef]]: его `ToSpec()` собирает словарь из подресурсов [[DerivedStatRuleDef]] и создаёт `StatRules`. Как правила доходят до героя и врагов: [[Характеристики в сцене]].

## Тесты

`tests/Stats/StatRulesTests.cs`: связи `Default` совпадают с таблицей, конструктор отвергает неверные правила, `DerivedFrom` перечисляет связанные производные в порядке `StatId` и пропускает связь с нулевым `PerPoint`, `StatBlock.Rules` отдаёт правила блока.
