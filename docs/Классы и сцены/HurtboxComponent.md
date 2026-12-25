---
tags: [класс, компонент]
---

# HurtboxComponent

Зона получения урона: место на теле, по которому можно попасть. Удар можно перехватить: свойство `Guard` ([[IHitGuard]]), у героя это щит или барьер мага. Класс `Game.Shared.HurtboxComponent` наследует `Area3D`, файл `shared/components/HurtboxComponent.cs`, помечен `[GlobalClass]`. Форму задаёт дочерний `CollisionShape3D` в сцене владельца.

## Настройки

| Что | Значение | Кто задаёт |
|---|---|---|
| `_health` (`[Export]`) | узел [[HealthComponent]] владельца | сцена владельца |
| `Stats` (`[Export]`, открытое, может быть пустым) | узел [[StatsComponent]] владельца | сцена владельца |
| `Guard` (открытое, не `[Export]`, может быть пустым) | перехватчик удара [[IHitGuard]] | владелец из кода: [[Hero]] ставит свой [[Shield]] или [[Barrier]] по приёму класса (`Hero.SetupMove`) |
| `DamageTakenFactor` (открытое, не `[Export]`) | множитель урона, прошедшего через перехватчик; 1 | талант «Толстая кожа» ([[Эффекты талантов воина]]) |
| `LastHealthLoss` (чтение) | сколько здоровья снял последний удар: у добитой цели — её остаток, а не весь урон | компонент; читают «Жажда крови» и похожие |
| `IsOwnerDead` (чтение) | мёртв ли владелец | компонент |
| слой | `HeroHurtbox` (4) у героя, `EnemyHurtbox` (5) у врагов | сцена владельца, константы в [[Layers]] |
| маска | 0 | компонент в `_Ready` |
| `Monitoring` / `Monitorable` | `false` / `true` | компонент в `_Ready`, через `SetDeferred` |

Зона только видна зонам атаки и сама никого не ищет. Маску и флаги `_Ready` перезаписывает, что бы ни стояло в сцене. Флаги пишутся через `SetDeferred` и применяются в конце кадра: узел может появиться из обработчика сигнала физики (враг по сигналу `Died`), а там прямая запись `Monitoring` и `Monitorable` даёт ошибку движка.

## Методы

- `bool TakeHit(float damage, Vector3 sourcePosition)` — если владелец мёртв или `damage <= 0`, ничего не делает и возвращает `false`. Если задан `Guard`, урон сначала идёт через `Guard.Filter(damage, sourcePosition)` (результат обрезается до `[0; damage]`): поглощённая часть больше нуля — сигнал `HitBlocked`; прошло 0 — здоровье не трогается, `HitTaken` нет, возврат `false`. Иначе (и без `Guard`) `_health.TakeDamage(прошедшее)`, сигнал `HitTaken` с прошедшим уроном и `true`. Удалённый узел-перехватчик (`IsInstanceValid`) зона забывает. Сам вызов — обёртка над `TakeHitDetailed(...).IsDealt`.
- `HitResult TakeHitFrom(float damage, in HitSource source, bool unblockable = false, bool isCritical = false, bool react = true)` — главный вход: то же, что `TakeHitDetailed`, но с полным источником удара ([[HitSource]]: место, характеристики атакующего, тип оружия). Перехватчик получает его в `FilterHit` ([[IHitGuard]]). Так щит узнаёт, кто ударил ([[Шипы на щите]]). Зовёт [[HitboxComponent]].
- `HitResult TakeHitDetailed(float damage, Vector3 sourcePosition, bool unblockable = false, bool isCritical = false, bool react = true)` — обёртка над `TakeHitFrom` с источником без атакующего; то же самое, но возвращает подробный итог. `isCritical` (шаг 12) на урон не влияет, только уходит в сигнал `HitResolved`. `react = false` — удар «без реакции»: урон проходит и `HitResolved` (цифра урона) приходит, а `HitTaken` нет — владелец не вспыхивает и не оглушается. Так бьют [[Шипы на щите]]; все остальные вызовы — с `true` по умолчанию. При `unblockable = true` (`HitboxComponent.Unblockable`, удар по площади) `Guard` не зовётся, если его `CatchesUnblockable` ложно (щит): урон идёт в здоровье целиком, `HitBlocked` нет, `Absorbed` 0. Барьер ([[Barrier]], `CatchesUnblockable = true`) зовётся и для такого удара. Итог: `Dealt` (сколько дошло до здоровья) и `Absorbed` (сколько поглотил `Guard`). Оба 0 — удар не прошёл (мёртв или урон не положительный); `Dealt == 0` и `Absorbed > 0` — удар целиком принял щит (`IsFullyAbsorbed`). Им пользуется [[HitboxComponent]]: по итогу она шлёт `HitLanded` с `Dealt` или `HitAbsorbed`.

`HitResult` — `readonly record struct` в `shared/components/HitResult.cs` (неизменяемая структура-значение, как `struct` с `const`-полями в C++), свойства `IsDealt` и `IsFullyAbsorbed`. Из GDScript метод не виден: тип не помещается в `Variant`. `damage` — готовый урон: броню и прочее зона атаки уже учла. Вызывает [[HitboxComponent]]; по результату она решает, слать ли `HitLanded`. Напрямую, мимо формулы, зовут отладочные щелчки [[EnemySandbox]].

`Stats` зона сама не читает: это характеристики цели для зоны атаки, оттуда берётся броня ([[Расчёт урона]]). Пустое поле — цель без брони.

## Сигналы

- `HitTaken(float damage, Vector3 sourcePosition)` — по нему владелец делает вспышку и отброс. `sourcePosition` — позиция атакующего, отброс идёт от неё. `damage` — то, что дошло до здоровья (после перехватчика).
- `HitBlocked(float absorbed, Vector3 sourcePosition)` — перехватчик поглотил часть удара или весь удар. Приходит до сигналов здоровья и `HitTaken`; при полном поглощении приходит только он. По нему герой играет клип `Block_Hit`.

- `HitResolved(float dealt, float absorbed, bool isCritical, Vector3 sourcePosition)` — шаг 12, итог удара для отклика ([[Отклик на попадание]]): один раз на удар и последним, после `HitBlocked`, сигналов здоровья и `HitTaken`. `dealt` — урон, дошедший до здоровья, но 0, если здоровье удар не приняло (неуязвимость, перехват смерти дополнительной жизнью — `HitTaken` в этих случаях приходит); `absorbed` — сколько поглотил перехватчик. Оба 0 — сигнала нет. Слушает [[HitFeedback]].

`HitTaken` приходит после сигналов здоровья, в том числе после `Died`, если удар смертельный.

## Связи

- Механизм целиком: [[Урон через зоны]]. Перехват щитом: [[Блок щитом]].
- Слои: [[Слои физики]].
