---
tags: [класс]
---

# AbilityContext

Что эффекту способности нужно от захода. Запись `Game.Abilities.AbilityContext`, файл `features/abilities/AbilityContext.cs`:

```csharp
public sealed record AbilityContext(
    Hero Hero, RunCombatEvents Events, Random Rng, Node Host, Func<string, AbilityEffect?> FindEffect,
    RunTalents? Talents)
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
| `FindEffect` | поиск эффекта другой взятой способности по Id; `null` — не взята или без эффекта. Это `RunAbilitiesController.GetEffect`, переданный как функция (`Func` — как `std::function`): усиление находит эффект своей применяемой, не зная контроллера ([[Усиления применяемых]]) |
| `Talents` | таланты захода ([[RunTalents]]): `Rank(id)` — итоговый ранг узла, `RankChanged` — его смена. `null` — у класса нет дерева. Эффекты узлов получают ранг готовым ([[TalentEffect]]) |
| `FindTalent` | поиск эффекта узла талантов по Id: узел, который меняет числа другого ([[NodeValueTalentDef]]) |
| `ProjectileParent` | куда класть снаряды способностей: `Hero.ProjectileParent`, иначе текущая сцена, иначе корень дерева |

Создаёт [[RunAbilitiesController]] в `Setup` и отдаёт каждому эффекту через `AbilityEffect.Bind` ([[AbilityEffect]]). Схема: [[Схема способностей]].
