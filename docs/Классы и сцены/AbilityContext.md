---
tags: [класс]
---

# AbilityContext

Что эффекту способности нужно от захода. Запись `Game.Abilities.AbilityContext`, файл `features/abilities/AbilityContext.cs`:

```csharp
public sealed record AbilityContext(Hero Hero, RunCombatEvents Events, Random Rng, Node Host)
{
    public Node ProjectileParent { get; }
}
```

`record` в C# — класс, у которого конструктор, свойства только для чтения и сравнение по значению написаны компилятором (как `struct` с `const`-полями и готовым `operator==` в C++).

| Поле | Смысл |
|---|---|
| `Hero` | герой захода ([[Hero]]): характеристики, здоровье, мана, прицел |
| `Events` | события боя захода ([[RunCombatEvents]]) |
| `Rng` | генератор захода (`System.Random`), общий с предложениями выбора |
| `Host` | узел-владелец эффектов — [[RunAbilitiesController]]: доступ к дереву сцены |
| `ProjectileParent` | куда класть снаряды способностей: `Hero.ProjectileParent`, иначе текущая сцена, иначе корень дерева |

Создаёт [[RunAbilitiesController]] в `Setup` и отдаёт каждому эффекту через `AbilityEffect.Bind` ([[AbilityEffect]]). Схема: [[Схема способностей]].
