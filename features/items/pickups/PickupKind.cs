namespace Game.Items;

/// <summary>
/// Вид подбираемого объекта на арене. Числа явные: в сценах .tscn хранится число,
/// поэтому значения не переставлять и не переиспользовать.
/// </summary>
public enum PickupKind
{
    Coin = 1,
    HealthPotion = 2,
    ManaPotion = 3,
    Buff = 4,
    Item = 5,
}
