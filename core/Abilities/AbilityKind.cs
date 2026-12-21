namespace Game.Core.Abilities;

/// <summary>Вид способности. Числа явные, не переставлять.</summary>
public enum AbilityKind
{
    /// <summary>Взял, и работает: раздвоение стрелы, шанс критического удара.</summary>
    Passive = 1,

    /// <summary>Вешается на клавишу Q или E и тратит ману: огненный шар, лечение. У героя их ровно две за заход.</summary>
    Active = 2,

    /// <summary>Улучшает одну конкретную применяемую способность (её Id в <see cref="AbilitySpec.Upgrades"/>).</summary>
    Upgrade = 3,
}
