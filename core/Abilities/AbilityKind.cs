namespace Game.Core.Abilities;

/// <summary>Вид способности. Числа явные, не переставлять.</summary>
public enum AbilityKind
{
    /// <summary>Взял, и работает: раздвоение стрелы, шанс критического удара.</summary>
    Passive = 1,

    /// <summary>Вешается на клавишу Q или E и тратит ману: огненный шар, лечение.</summary>
    Active = 2,
}
