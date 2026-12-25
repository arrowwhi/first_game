using Godot;

namespace Game.Hud;

/// <summary>
/// Короткое сообщение о добыче: значок и «Подобран: название (редкость)» (у именного — «(Именной)»), «Рюкзак полон»
/// «Новый уровень N: +K очков» или «Очки талантов: +K» (у талантов свой экземпляр, в <see cref="RunTalentsScreen"/>:
/// уровень и очко часто приходят с одного убийства). Висит <c>_showTime</c> секунд,
/// новое сообщение заменяет прежнее и заново заводит время. Виджет только показывает: что и когда показать,
/// решает презентер: <see cref="HudRoot"/> или <see cref="RunTalentsScreen"/>.
/// </summary>
public partial class LootToast : PanelContainer
{
    [Export] private Label _label = null!;

    /// <summary>Значок подобранного предмета слева от текста; у остальных сообщений скрыт.</summary>
    [Export] private TextureRect _icon = null!;

    /// <summary>
    /// Насколько значок светлее цвета надписи: 0 — ровно цвет редкости, 1 — белый. Как у ячейки предмета
    /// (<c>UiColors.IconWhiteness</c>), но здесь своё поле: HUD не берёт цвета из темы лагеря.
    /// </summary>
    [Export(PropertyHint.Range, "0,1,0.05")] private float _iconWhiteness = 0.35f;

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

    /// <summary>Подпись вместо редкости у именного предмета.</summary>
    [Export] private string _namedName = "Именной";

    /// <summary>Цвет надписи у именного предмета: тот же золотисто-оранжевый, что в теме (ItemColors/named).</summary>
    [Export] private Color _namedColor = new(1f, 0.55f, 0.15f);

    [Export] private Color _warningColor = new(1f, 0.6f, 0.3f);

    /// <summary>Шаблон нового уровня: {0} — уровень, {1} — сколько очков пришло.</summary>
    [Export] private string _levelUpFormat = "Новый уровень {0}: +{1} очков";

    [Export] private Color _levelUpColor = new(1f, 0.85f, 0.3f);

    /// <summary>Шаблон новых временных очков талантов: {0} — сколько пришло, {1} — сколько свободно.</summary>
    [Export] private string _talentPointsFormat = "Очки талантов: +{0}, свободно {1}";

    [Export] private Color _talentPointsColor = new(0.55f, 1f, 0.55f);

    /// <summary>Сколько секунд висит сообщение. Оформление, не игровое число.</summary>
    [Export] private float _showTime = 2.5f;

    private double _timeLeft;

    /// <summary>Текст сейчас. Для проверок скриптом.</summary>
    public string Message => _label.Text;

    /// <summary>Видно ли сообщение. Для проверок скриптом.</summary>
    public bool IsShown => Visible;

    /// <summary>Значок, видный сейчас; <c>null</c> — без значка. Для проверок скриптом.</summary>
    public Texture2D? ShownIcon => _icon.Visible ? _icon.Texture : null;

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

    /// <summary>
    /// Подобран предмет. <paramref name="rarity"/> — число Rarity (1–4); <paramref name="named"/> — именной предмет:
    /// вместо редкости подпись «Именной» и свой цвет; <paramref name="icon"/> — значок предмета слева от текста,
    /// подкрашенный цветом надписи (<c>null</c> — без значка). Сигнатура совпадает с сигналом
    /// <c>LootController.ItemPicked</c>, поэтому метод подписывается на него напрямую.
    /// </summary>
    public void ShowItem(string name, int rarity, bool named = false, Texture2D? icon = null)
    {
        if (named)
        {
            Display(string.Format(_itemFormat, name, _namedName), _namedColor, icon);
            return;
        }

        int index = rarity - 1;
        bool known = index >= 0 && index < _rarityNames.Length;
        Display(string.Format(_itemFormat, name, known ? _rarityNames[index] : rarity.ToString()),
            index >= 0 && index < _rarityColors.Length ? _rarityColors[index] : Colors.White, icon);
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

    /// <summary>Опыт захода дал <paramref name="gained"/> временных очков талантов, свободно <paramref name="free"/>.</summary>
    public void ShowTalentPoints(int gained, int free)
    {
        Display(string.Format(_talentPointsFormat, gained, free), _talentPointsColor);
    }

    private void Display(string text, Color color, Texture2D? icon = null)
    {
        _label.Text = text;
        _label.AddThemeColorOverride("font_color", color);
        _icon.Texture = icon;
        _icon.Visible = icon != null;
        _icon.SelfModulate = color.Lerp(Colors.White, _iconWhiteness);
        _timeLeft = _showTime;
        Visible = true;
        SetProcess(true);
    }
}
