using Game.Abilities;
using Godot;

namespace Game.Hud;

/// <summary>
/// Карточка способности на экране выбора: название, вид, у усиления — чью применяемую оно улучшает
/// («Усиление: Огненный шар»), описание и «взято N из M». Виджет: только показывает и сообщает о выборе сигналом
/// Clicked (щелчок мышью или ui_accept в фокусе). Модель не меняет.
/// </summary>
public partial class AbilityCard : Button
{
    /// <summary>Игрок выбрал эту карточку: Id показанной способности.</summary>
    [Signal] public delegate void ClickedEventHandler(string id);

    [Export] private Label _titleLabel = null!;
    [Export] private Label _descriptionLabel = null!;
    [Export] private Label _takenLabel = null!;
    [Export] private Label _kindLabel = null!;

    /// <summary>Строка «Усиление: …» с названием улучшаемой применяемой; у остальных видов скрыта.</summary>
    [Export] private Label _upgradeLabel = null!;

    private string _id = "";
    private string _takenFormat = "";
    private string _upgradeFormat = "";

    /// <summary>Id показанной способности; пусто — карточка ещё ничего не показывала.</summary>
    public string AbilityId => _id;

    /// <summary>Название на карточке. Для проверок скриптом.</summary>
    public string Title => _titleLabel.Text;

    /// <summary>Строка «взято N из M». Для проверок скриптом.</summary>
    public string TakenText => _takenLabel.Text;

    /// <summary>Строка «Усиление: …»; пусто — не усиление. Для проверок скриптом.</summary>
    public string UpgradeText => _upgradeLabel.Visible ? _upgradeLabel.Text : "";

    public override void _Ready()
    {
        _takenFormat = _takenLabel.Text;
        _upgradeFormat = _upgradeLabel.Text;
        // Кнопка — сам виджет и живёт столько же: отписка не нужна.
        Pressed += OnPressed;
    }

    /// <summary>
    /// Показывает способность. times — сколько раз она уже взята в заходе; upgradeTarget — название применяемой,
    /// которую улучшает усиление (у остальных видов не нужно). Объект ресурса только читается
    /// (CLAUDE.md, «Интерфейс», п. 5). Не «Show»: это имя уже занято методом CanvasItem.Show().
    /// </summary>
    public void Display(AbilityDef def, int times, string? upgradeTarget = null)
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
        bool isUpgrade = def.Kind == Game.Core.Abilities.AbilityKind.Upgrade;
        // Строка «Усиление: …» уже говорит о виде, вторая строка «усиление» не нужна.
        _kindLabel.Visible = !isUpgrade;
        _upgradeLabel.Visible = isUpgrade;
        // Название применяемой ищет презентер; не передал — показываем её Id из ресурса.
        _upgradeLabel.Text = isUpgrade
            ? string.Format(_upgradeFormat, string.IsNullOrEmpty(upgradeTarget) ? def.Upgrades : upgradeTarget)
            : "";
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
