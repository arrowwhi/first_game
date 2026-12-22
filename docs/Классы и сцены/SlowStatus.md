---
tags: [класс]
---

# SlowStatus

Замедление на время. Класс `Game.Abilities.SlowStatus : Node`, файл `features/abilities/active/SlowStatus.cs`, без сцены. Узел создаётся кодом дочерним [[StatsComponent]] цели и сам удаляется по концу таймера.

| Член | Что делает |
|---|---|
| `static SlowStatus? Apply(StatsComponent stats, object key, float percent, float duration)` | замедлить: есть замедление с этим ключом — обновить (длительность не короче оставшейся, доля заменяется); иначе новый узел и модификатор `MoveSpeed` (`Percent`, источник — узел). Цель удалена, вне дерева, длительность ≤ 0 — `null` |
| `static SlowStatus? Find(StatsComponent stats, object key)` | замедление цели с этим ключом |
| `float Percent` | доля: −0,5 — вдвое |
| `float TimeLeft` | сколько осталось, с |
| `object Key` | кто замедляет |

Отсчёт — в `_PhysicsProcess` (как перезарядки, допуск 1e-4 с). По концу: `RemoveBySource(this)` на блоке цели и `QueueFree`. Вместе с целью узел уходит сам, ничего не снимая.

Как работает: [[Замедление]]. Пользуются [[IceWaveEffect]] и [[FreezeEffect]].
