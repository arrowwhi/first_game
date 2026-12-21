namespace Game.Core.Progression;

/// <summary>
/// Чем закончилась попытка покупки в <see cref="Shop.TryBuy"/>. При любом отказе ничего не меняется.
/// Числа явные: значение могут показывать и записывать по числу, поэтому не переставлять и не переиспользовать.
/// </summary>
public enum PurchaseResult
{
    /// <summary>Куплено: золото списано, предмет в рюкзаке, из ассортимента он ушёл.</summary>
    Bought = 1,

    /// <summary>Такого предмета в ассортименте нет (уже куплен или ассортимент обновился).</summary>
    NotInStock = 2,

    /// <summary>Не хватает золота.</summary>
    NotEnoughGold = 3,

    /// <summary>Рюкзак полон.</summary>
    BackpackFull = 4,
}
