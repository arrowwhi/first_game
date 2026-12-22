using Game.Abilities;
using Godot;

namespace Game.Hud;

/// <summary>
/// Карточка способности на экране выбора: название, описание и «взято N из M». Виджет: только показывает
/// и сообщает о выборе сигналом Clicked (щелчок мышью или ui_accept в фокусе). Модель не меняет.
/// </summary>
public partial class AbilityCard : Button
{
    /// <summary>Игрок выбрал эту карточку: Id показанной способности.</summary>
    [Signal] public delegate void ClickedEventHandler(string id);

    [Export] private Label _titleLabel = null!;
    [Export] private Label _descriptionLabel = null!;
    [Export] private Label _takenLabel = null!;
    [Export] private Label _kindLabel = null!;

    private string _id = "";
    private string _takenFormat = "";

    /// <summary>Id показанной способности; пусто — карточка ещё ничего не показывала.</summary>
    public string AbilityId => _id;

    /// <summary>Название на карточке. Для проверок скриптом.</summary>
    public string Title => _titleLabel.Text;

    /// <summary>Строка «взято N из M». Для проверок скриптом.</summary>
    public string TakenText => _takenLabel.Text;

    public override void _Ready()
    {
        _takenFormat = _takenLabel.Text;
        // Кнопка — сам виджет и живёт столько же: отписка не нужна.
        Pressed += OnPressed;
    }

    /// <summary>
    /// Показывает способность. times — сколько раз она уже взята в заходе. Объект ресурса только читается
    /// (CLAUDE.md, «Интерфейс», п. 5). Не «Show»: это имя уже занято методом CanvasItem.Show().
    /// </summary>
    public void Display(AbilityDef def, int times)
    {
        _id = def.Id;
        _titleLabel.Text = string.IsNullOrEmpty(def.DisplayName) ? def.Id : def.DisplayName;
        _descriptionLabel.Text = def.Description;
        _kindLabel.Text = def.Kind switch
        {
            Game.Core.Abilities.AbilityKind.Active => "применяемая",
            Game.Core.Abilities.AbilityKind.Upgrade => "усиление",
            _ => "пассивная",
        };
        // Предел 1 — «взято 0 из 1» ничего не говорит игроку, строку прячем.
        _takenLabel.Visible = def.MaxTakes > 1;
        _takenLabel.Text = string.Format(_takenFormat, times, def.MaxTakes);
    }

    private void OnPressed()
    {
        if (_id != "")
            EmitSignalClicked(_id);
    }
}
