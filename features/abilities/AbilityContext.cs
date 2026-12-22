using System;
using Game.Player;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Что эффекту способности доступно в заходе: герой, события боя захода, генератор случайных чисел, узел-хозяин
/// (контроллер способностей, через него — дерево сцены) и поиск эффекта другой взятой способности по Id
/// (<see cref="FindEffect"/>: усиление находит эффект своей применяемой). Создаёт <see cref="RunAbilitiesController"/>
/// в Setup, один на заход, и отдаёт каждому эффекту при создании.
/// </summary>
// sealed record с позиционными параметрами — неизменяемый класс с конструктором и свойствами только для чтения,
// как struct с const-полями в C++. Func<string, AbilityEffect?> — ссылка на функцию, как std::function:
// свойство FindEffect вызывается как метод, Context.FindEffect("fireball").
public sealed record AbilityContext(
    Hero Hero,
    RunCombatEvents Events,
    Random Rng,
    Node Host,
    Func<string, AbilityEffect?> FindEffect)
{
    /// <summary>
    /// Куда класть снаряды и взрывы способностей: туда же, куда оружие героя кладёт свои (узел мира, переживает смену
    /// оружия). Не задан — текущая сцена дерева, как у оружия.
    /// </summary>
    public Node ProjectileParent => Hero.ProjectileParent ?? Host.GetTree().CurrentScene ?? Host.GetTree().Root;
}
