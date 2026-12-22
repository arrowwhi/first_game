---
tags: [класс]
---

# RunCombatEvents

События боя одного захода — точки расширения для способностей. Обычный класс C# `Game.Abilities.RunCombatEvents` (не узел), файл `features/abilities/RunCombatEvents.cs`. Как устроено: [[События боя захода]].

```csharp
public sealed class RunCombatEvents
{
    public event Action<Weapon, Projectile>? ShotFired;
    public void RaiseShotFired(Weapon weapon, Projectile projectile);
}
```

| Член | Смысл |
|---|---|
| `ShotFired` | герой выстрелил обычной атакой: оружие ([[Weapon]], по нему тип и доступ к дополнительному выстрелу) и снаряд ([[Projectile]]) сразу после запуска. Дополнительные снаряды сюда не приходят |
| `RaiseShotFired` | разослать «при выстреле»; зовёт [[RunController]] по сигналу `Hero.ShotFired` |

`event` в C# — список обработчиков, как `std::vector<std::function<...>>`, вызвать который может только сам класс.

Сейчас здесь только «при выстреле»: то, что нужно трём первым способностям. «При убийстве» и «при блоке» добавятся со способностями, которым они нужны (план).

## Кто создаёт и кто слушает

- Создаёт [[RunController]] (поле, живёт столько же, сколько он) и передаёт в `RunAbilitiesController.Setup`. В тестовой сцене [[AbilityTest]] его создаёт сама сцена.
- Слушает [[RunAbilitiesController]] (раздвоение стрелы, [[Раздвоение стрелы]]).

Тип лежит в `features/abilities/`, а не в `run/`: способности левее захода в порядке фич (`CLAUDE.md`, правило зависимостей 3), им нужно на него подписаться.
