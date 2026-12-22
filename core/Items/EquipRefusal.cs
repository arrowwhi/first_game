namespace Game.Core.Items;

/// <summary>
/// Почему предмет нельзя надеть в место (<see cref="Equipment.CheckEquip"/>). По причине интерфейс лагеря
/// пишет игроку текст отказа. Порядок проверок: место, уже надет, слот щита, класс; первая не прошедшая и есть
/// причина. Поэтому щит у лучника — <see cref="NoShieldSlot"/>, а не <see cref="WrongClass"/>: так понятнее игроку.
/// Числа явные, как у остальных перечислений: значения не переставлять и не переиспользовать.
/// </summary>
public enum EquipRefusal
{
    /// <summary>Отказа нет: предмет можно надеть.</summary>
    None = 0,

    /// <summary>Тип предмета не подходит к месту (<see cref="EquipSlotExtensions.Accepts"/>): шлем в место для оружия.</summary>
    WrongSlot = 1,

    /// <summary>Этот экземпляр уже надет, в том числе в это же место.</summary>
    AlreadyEquipped = 2,

    /// <summary>Оружие или щит другого класса (<see cref="ItemBaseSpec.HeroClass"/> не равен <see cref="Equipment.Class"/>).</summary>
    WrongClass = 3,

    /// <summary>У класса героя нет слота щита (<see cref="Equipment.HasShieldSlot"/>), а предмет — щит.</summary>
    NoShieldSlot = 4,
}
