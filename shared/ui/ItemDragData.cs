using Game.Core.Items;
using Godot;

namespace Game.Shared;

/// <summary>
/// Что тащат мышью из <see cref="ItemCell"/>: адрес ячейки-источника, сам предмет и ячейка-источник.
/// Это данные перетаскивания Godot (<c>_GetDragData</c>), поэтому класс — объект движка: <c>_CanDropData</c>
/// и <c>_DropData</c> получают их как <see cref="Variant"/>. Предмет только читается.
/// </summary>
// RefCounted — объект движка со счётчиком ссылок, как std::shared_ptr: удалится сам, когда его отпустят все.
public partial class ItemDragData : RefCounted
{
    /// <summary>Пустой конструктор нужен движку: объекты движка он умеет создавать только так.</summary>
    public ItemDragData()
    {
    }

    public ItemDragData(Variant from, ItemInstance item, ItemCell source)
    {
        From = from;
        Item = item;
        Source = source;
    }

    /// <summary>Адрес ячейки-источника (<see cref="ItemCell.Address"/>): что он значит, решает экран.</summary>
    public Variant From { get; private set; }

    /// <summary>Предмет в ячейке-источнике в момент начала перетаскивания.</summary>
    public ItemInstance Item { get; private set; } = null!;

    /// <summary>Ячейка-источник: по ней ячейка отличает перетаскивание на саму себя.</summary>
    public ItemCell? Source { get; private set; }
}
