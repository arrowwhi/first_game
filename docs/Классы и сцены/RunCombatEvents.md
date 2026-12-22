---
tags: [класс]
---

# RunCombatEvents

События боя одного захода — точки расширения для способностей. Обычный класс C# `Game.Abilities.RunCombatEvents` (не узел), файл `features/abilities/RunCombatEvents.cs`. Как устроено: [[События боя захода]].

```csharp
public sealed class RunCombatEvents
{
    public event Action<Weapon, Projectile>? ShotFired;
    public event Action<string, Vector3>? EnemyKilled;
    public void RaiseShotFired(Weapon weapon, Projectile projectile);
    public void RaiseEnemyKilled(string enemyId, Vector3 position);
}
```

| Член | Смысл |
|---|---|
| `ShotFired` | герой выстрелил обычной атакой: оружие ([[Weapon]], по нему тип и доступ к дополнительному выстрелу) и снаряд ([[Projectile]]) сразу после запуска. Дополнительные снаряды сюда не приходят |
| `RaiseShotFired` | разослать «при выстреле»; зовёт [[RunController]] по сигналу `Hero.ShotFired` |
| `EnemyKilled` | умер враг захода: `EnemyDef.Id` (пусто, если не задан) и место смерти. Один раз на врага, кто бы его ни убил; приходит и после поражения |
| `RaiseEnemyKilled` | разослать «при убийстве»; зовёт [[RunController]] при смерти врага, сразу после своего сигнала `EnemyDied` |

`event` в C# — список обработчиков, как `std::vector<std::function<...>>`, вызвать который может только сам класс.

Событие добавляется вместе со способностью, которая его слушает. «При блоке» пока в плане ([[События боя захода]]).

## Кто создаёт и кто слушает

- Создаёт [[RunController]] (поле, живёт столько же, сколько он) и передаёт в `RunAbilitiesController.Setup`. В тестовой сцене [[AbilityTest]] его создаёт сама сцена.
- Слушают эффекты способностей, пока подключены: [[SplitArrowEffect]] — «при выстреле» ([[Раздвоение стрелы]]), [[HealOnKillEffect]] — «при убийстве» ([[HealOnKillDef]]).

Тип лежит в `features/abilities/`, а не в `run/`: способности левее захода в порядке фич (`CLAUDE.md`, правило зависимостей 3), им нужно на него подписаться.
