using System;
using Game.Core.Talents;
using Game.Player;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Что эффекту способности доступно в заходе: герой, события боя захода, генератор случайных чисел, узел-хозяин
/// (контроллер способностей, через него — дерево сцены) и поиск эффекта другой взятой способности по Id
/// (<see cref="FindEffect"/>: усиление находит эффект своей применяемой). Создаёт <see cref="RunAbilitiesController"/>
/// в Setup, один на заход, и отдаёт каждому эффекту при создании.
/// <para>
/// <see cref="Talents"/> — единственное место, где эффекты узнают ранг узла дерева талантов: <see cref="RunTalents.Rank"/>
/// (постоянный вместе с временным) сейчас и <see cref="RunTalents.RankChanged"/> при покупке в перерыве. <c>null</c> —
/// у класса нет дерева или сцена без профиля. Объект Core живёт столько же, сколько заход, поэтому эффект отписывается
/// от него в <see cref="AbilityEffect.OnDetached"/>, как от событий боя. Как узел становится эффектом —
/// docs, «Дерево талантов». <see cref="FindTalent"/> — эффект узла (<see cref="TalentEffect"/>) по Id; <c>null</c> — нет.
/// </para>
/// </summary>
// sealed record с позиционными параметрами — неизменяемый класс с конструктором и свойствами только для чтения,
// как struct с const-полями в C++. Func<string, AbilityEffect?> — ссылка на функцию, как std::function:
// свойство FindEffect вызывается как метод, Context.FindEffect("fireball").
public sealed record AbilityContext(
    Hero Hero,
    RunCombatEvents Events,
    Random Rng,
    Node Host,
    Func<string, AbilityEffect?> FindEffect,
    RunTalents? Talents,
    Func<string, TalentEffect?> FindTalent)
{
    /// <summary>
    /// Куда класть снаряды и взрывы способностей: туда же, куда оружие героя кладёт свои (узел мира, переживает смену
    /// оружия). Не задан — текущая сцена дерева, как у оружия.
    /// </summary>
    public Node ProjectileParent => Hero.ProjectileParent ?? Host.GetTree().CurrentScene ?? Host.GetTree().Root;
}
