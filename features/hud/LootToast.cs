using Godot;

namespace Game.Hud;

/// <summary>
/// Короткое сообщение о добыче: «Подобран: название (редкость)», «Рюкзак полон» или «Новый уровень N: +K очков». Висит <c>_showTime</c> секунд,
/// новое сообщение заменяет прежнее и заново заводит время. Виджет только показывает: что и когда показать,
/// решает презентер <see cref="HudRoot"/>.
/// </summary>
public partial class LootToast : PanelContainer
{
    [Export] private Label _label = null!;

    /// <summary>Шаблон подбора предмета: {0} — название, {1} — редкость.</summary>
    [Export] private string _itemFormat = "Подобран: {0} ({1})";

    [Export] private string _backpackFullText = "Рюкзак полон";

    /// <summary>Названия редкостей по числу Rarity − 1. Строки интерфейса.</summary>
    [Export] private string[] _rarityNames = ["Обычный", "Необычный", "Редкий", "Эпический"];

    /// <summary>Цвет надписи по числу Rarity − 1.</summary>
    [Export] private Color[] _rarityColors =
    [
        new(0.92f, 0.92f, 0.88f), new(0.45f, 1f, 0.45f), new(0.45f, 0.65f, 1f), new(0.85f, 0.5f, 1f),
    ];

    [Export] private Color _warningColor = new(1f, 0.6f, 0.3f);

    /// <summary>Шаблон нового уровня: {0} — уровень, {1} — сколько очков пришло.</summary>
    [Export] private string _levelUpFormat = "Новый уровень {0}: +{1} очков";

    [Export] private Color _levelUpColor = new(1f, 0.85f, 0.3f);

    /// <summary>Сколько секунд висит сообщение. Оформление, не игровое число.</summary>
    [Export] private float _showTime = 2.5f;

    private double _timeLeft;

    /// <summary>Текст сейчас. Для проверок скриптом.</summary>
    public string Message => _label.Text;

    /// <summary>Видно ли сообщение. Для проверок скриптом.</summary>
    public bool IsShown => Visible;

    public override void _Ready()
    {
        Visible = false;
        SetProcess(false);
    }

    public override void _Process(double delta)
    {
        _timeLeft -= delta;
        if (_timeLeft <= 0.0)
        {
            Visible = false;
            SetProcess(false);
        }
    }

    /// <summary>Подобран предмет. <paramref name="rarity"/> — число Rarity (1–4).</summary>
    public void ShowItem(string name, int rarity)
    {
        int index = rarity - 1;
        bool known = index >= 0 && index < _rarityNames.Length;
        Display(string.Format(_itemFormat, name, known ? _rarityNames[index] : rarity.ToString()),
            index >= 0 && index < _rarityColors.Length ? _rarityColors[index] : Colors.White);
    }

    /// <summary>Предмет не подобран: рюкзак полон.</summary>
    public void ShowBackpackFull()
    {
        Display(_backpackFullText, _warningColor);
    }

    /// <summary>Герой получил уровень <paramref name="level"/> и <paramref name="points"/> свободных очков.</summary>
    public void ShowLevelUp(int level, int points)
    {
        Display(string.Format(_levelUpFormat, level, points), _levelUpColor);
    }

    private void Display(string text, Color color)
    {
        _label.Text = text;
        _label.AddThemeColorOverride("font_color", color);
        _timeLeft = _showTime;
        Visible = true;
        SetProcess(true);
    }
}
