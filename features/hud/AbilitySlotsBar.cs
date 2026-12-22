using Game.Abilities;
using Godot;

namespace Game.Hud;

/// <summary>
/// Значки применяемых способностей Q и E в правом нижнем углу HUD: название (и значок, если задан), цена в мане,
/// затемнение с остатком перезарядки и признак «не хватает маны»; пустой слот подписан «пусто».
/// Один скрипт без отдельного презентера (CLAUDE.md, «Интерфейс», п. 6): модель — RunAbilitiesController,
/// её только читает. Перезарядка и мана меняются каждый кадр, поэтому картинка обновляется в _Process.
/// Без модели строка скрыта.
/// </summary>
public partial class AbilitySlotsBar : HBoxContainer
{
    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    [Export] private RunAbilitiesController? _abilities;

    /// <summary>Узлы слотов по порядку: Q, E. У каждого дочерние NameLabel, CostLabel, Icon, CooldownShade, CooldownLabel.</summary>
    [Export] private Godot.Collections.Array<Control> _slots = new();

    [Export] private Color _costColor = new(0.7f, 0.6f, 1f);
    [Export] private Color _noManaColor = new(1f, 0.35f, 0.3f);

    /// <summary>Подпись пустого слота.</summary>
    [Export] private string _emptyName = "пусто";

    // Части слотов, найденные в _Ready: [i] — слот i.
    private Label[] _names = System.Array.Empty<Label>();
    private Label[] _costs = System.Array.Empty<Label>();
    private TextureRect[] _icons = System.Array.Empty<TextureRect>();
    private Control[] _shades = System.Array.Empty<Control>();
    private Label[] _cooldownLabels = System.Array.Empty<Label>();
    private string _costFormat = "";

    /// <summary>Название в слоте (0 — Q, 1 — E) сейчас. Для проверок скриптом.</summary>
    public string GetSlotName(int slot) => slot >= 0 && slot < _names.Length ? _names[slot].Text : "";

    /// <summary>Виден ли признак «не хватает маны» у слота. Для проверок скриптом.</summary>
    public bool ShowsNoMana(int slot) => slot >= 0 && slot < _costs.Length && _costs[slot].Visible
        && _costs[slot].GetThemeColor("font_color") == _noManaColor;

    /// <summary>Видна ли перезарядка у слота. Для проверок скриптом.</summary>
    public bool ShowsCooldown(int slot) => slot >= 0 && slot < _shades.Length && _shades[slot].Visible;

    /// <summary>Подключает способности захода. Можно звать до и после добавления в дерево.</summary>
    public void Setup(RunAbilitiesController abilities)
    {
        _abilities = abilities;
        if (IsNodeReady())
            Refresh();
    }

    public override void _Ready()
    {
        int count = _slots.Count;
        _names = new Label[count];
        _costs = new Label[count];
        _icons = new TextureRect[count];
        _shades = new Control[count];
        _cooldownLabels = new Label[count];
        for (int i = 0; i < count; i++)
        {
            // Пути вниз по дереву слота: свои дочерние узлы, без «..».
            _names[i] = _slots[i].GetNode<Label>("NameLabel");
            _costs[i] = _slots[i].GetNode<Label>("CostLabel");
            _icons[i] = _slots[i].GetNode<TextureRect>("Icon");
            _shades[i] = _slots[i].GetNode<Control>("CooldownShade");
            _cooldownLabels[i] = _slots[i].GetNode<Label>("CooldownLabel");
        }
        if (count > 0)
            _costFormat = _costs[0].Text;
        Refresh();
    }

    public override void _Process(double delta)
    {
        Refresh();
    }

    private void Refresh()
    {
        RunAbilitiesController? model = _abilities != null && IsInstanceValid(_abilities) ? _abilities : null;
        Visible = model != null;
        if (model == null)
            return;

        for (int i = 0; i < _slots.Count; i++)
        {
            AbilityDef? def = model.GetSlotDef(i);
            bool filled = def != null;
            // Пустой слот бледнее: видно, что его ещё не выбрали.
            _slots[i].Modulate = filled ? Colors.White : new Color(1f, 1f, 1f, 0.55f);
            _names[i].Text = def == null ? _emptyName : string.IsNullOrEmpty(def.DisplayName) ? def.Id : def.DisplayName;

            _icons[i].Texture = def?.Icon;
            _icons[i].Visible = def?.Icon != null;

            float cost = model.GetManaCost(i);
            _costs[i].Visible = filled && cost > 0f;
            _costs[i].Text = string.Format(_costFormat, Mathf.RoundToInt(cost));
            _costs[i].AddThemeColorOverride("font_color", model.HasManaFor(i) ? _costColor : _noManaColor);

            // Затемнение сверху вниз по доле оставшейся перезарядки: тает снизу вверх, как часы.
            float fraction = model.GetCooldownFraction(i);
            bool cooling = filled && fraction > 0f;
            _shades[i].Visible = cooling;
            _shades[i].AnchorBottom = fraction;
            _cooldownLabels[i].Visible = cooling;
            if (cooling)
                _cooldownLabels[i].Text = model.GetCooldownLeft(i).ToString("0.0");
        }
    }
}
