---
tags: [класс, компонент]
---

# HurtboxComponent

Зона получения урона: место на теле, по которому можно попасть. Класс `Game.Shared.HurtboxComponent` наследует `Area3D`, файл `shared/components/HurtboxComponent.cs`, помечен `[GlobalClass]`. Форму задаёт дочерний `CollisionShape3D` в сцене владельца.

## Настройки

| Что | Значение | Кто задаёт |
|---|---|---|
| `_health` (`[Export]`) | узел [[HealthComponent]] владельца | сцена владельца |
| слой | `HeroHurtbox` (4) у героя, `EnemyHurtbox` (5) у врагов | сцена владельца, константы в [[Layers]] |
| маска | 0 | компонент в `_Ready` |
| `Monitoring` / `Monitorable` | `false` / `true` | компонент в `_Ready`, через `SetDeferred` |

Зона только видна зонам атаки и сама никого не ищет. Маску и флаги `_Ready` перезаписывает, что бы ни стояло в сцене. Флаги пишутся через `SetDeferred` и применяются в конце кадра: узел может появиться из обработчика сигнала физики (враг по сигналу `Died`), а там прямая запись `Monitoring` и `Monitorable` даёт ошибку движка.

## Методы

- `bool TakeHit(float damage, Vector3 sourcePosition)` — если владелец мёртв или `damage <= 0`, ничего не делает и возвращает `false`. Иначе `_health.TakeDamage(damage)`, сигнал `HitTaken` и `true`. Вызывает [[HitboxComponent]]; по результату она решает, слать ли `HitLanded`.

## Сигналы

- `HitTaken(float damage, Vector3 sourcePosition)` — по нему владелец делает вспышку и отброс. `sourcePosition` — позиция атакующего, отброс идёт от неё.

Сигнал приходит после сигналов здоровья, в том числе после `Died`, если удар смертельный.

## Связи

- Механизм целиком: [[Урон через зоны]].
- Слои: [[Слои физики]].
