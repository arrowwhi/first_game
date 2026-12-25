using System.Collections.Generic;
using Game.Shared;
using Godot;

namespace Game.Camp;

/// <summary>
/// Колонка выбора ветки на вкладке «Таланты»: стоит на месте стихийной ветки мага, пока стихия не выбрана или игрок
/// её меняет. Это вид (CLAUDE.md, «Интерфейс»): кнопка на каждую ветку группы, о щелчке и наведении сообщает
/// сигналами с Id ветки. Выбирает экран (<see cref="TalentsScreen"/>).
/// </summary>
public partial class TalentChoicePanel : MarginContainer
{
    [Signal]
    public delegate void BranchPressedEventHandler(string branchId);

    [Signal]
    public delegate void BranchHoveredEventHandler(string branchId);

    [Export] private Label _message = null!;
    [Export] private Container _buttonBox = null!;
    [Export] private Vector2 _buttonSize = new(0, 48);

    private readonly Dictionary<string, Button> _buttons = new();

    /// <summary>Пояснение над кнопками. Для проверок скриптом.</summary>
    public string MessageText => _message.Text;

    /// <summary>Id веток на выбор по порядку. Для проверок скриптом.</summary>
    public string[] BranchIds => [.. _buttons.Keys];

    /// <summary>Кнопка ветки; <c>null</c> — такой нет. Для проверок скриптом.</summary>
    public Button? BranchButton(string branchId) => _buttons.GetValueOrDefault(branchId);

    /// <summary>Ветки на выбор. Зовётся один раз, для нового выбора экран создаёт новую колонку.</summary>
    public void Setup(IEnumerable<TalentBranchDef> branches)
    {
        foreach (TalentBranchDef branch in branches)
        {
            string id = branch.Id;
            var button = new Button { Text = branch.Title, CustomMinimumSize = _buttonSize, FocusMode = FocusModeEnum.None };
            // Кнопки — дети колонки и живут столько же: отписка не нужна.
            button.Pressed += () => EmitSignal(SignalName.BranchPressed, id);
            button.MouseEntered += () => EmitSignal(SignalName.BranchHovered, id);
            _buttonBox.AddChild(button);
            _buttons.Add(id, button);
        }
    }

    /// <summary>Пояснение над кнопками.</summary>
    public void ShowMessage(string text) => _message.Text = text;
}
