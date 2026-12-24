using Game.Core.Items;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Превью предмета в админке: ячейка (<see cref="ItemCell"/>) и подсказка (<see cref="ItemTooltip"/>) на экземпляре,
/// который собрал экран, — так предмет увидит игрок. Значок берётся у поставщика текстов
/// (<see cref="IItemTextSource.Icon"/>, то есть у копии базы данных админки); без значка ячейка рисует букву типа. Виджет: показывает и сообщает сигналом <see cref="LevelChanged"/>, что выбран другой уровень предмета.
/// </summary>
public partial class AdminItemPreview : VBoxContainer
{
    /// <summary>Игрок выбрал уровень предмета для превью.</summary>
    [Signal] public delegate void LevelChangedEventHandler(int level);

    [Export] private ItemCell _cell = null!;
    [Export] private ItemTooltip _tooltip = null!;
    [Export] private SpinBox _level = null!;
    [Export] private Label _message = null!;

    /// <summary>Уровень предмета в превью.</summary>
    public int Level => (int)_level.Value;

    /// <summary>Название предмета в подсказке; пусто — предмета нет. Для проверок скриптом.</summary>
    public string ItemName { get; private set; } = "";

    /// <summary>Ячейка превью. Для проверок скриптом.</summary>
    public ItemCell Cell => _cell;

    public override void _Ready()
    {
        _level.ValueChanged += v => EmitSignalLevelChanged((int)v);
    }

    /// <summary>Показывает предмет или текст, почему его нет.</summary>
    public void ShowItem(ItemInstance? item, IItemTextSource texts, string message)
    {
        _cell.ShowItem(item, item is null ? null : texts.Icon(item));
        _message.Text = message;
        _message.Visible = message != "";
        _tooltip.Setup(texts);
        if (item is null)
        {
            _tooltip.Hide();
            ItemName = "";
            return;
        }

        _tooltip.ShowFor(item);
        ItemName = ItemTextFormat.ItemName(item, texts);
    }
}
