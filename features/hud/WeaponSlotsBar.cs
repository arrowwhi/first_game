using Game.Items;
using Game.Player;
using Game.Weapons;
using Godot;

namespace Game.Hud;

/// <summary>
/// Строка слотов оружия в HUD: значок и название оружия в слотах 1 и 2 (WeaponDef.DisplayName), оружие в руках выделено.
/// Один скрипт без отдельного презентера (CLAUDE.md, «Интерфейс», п. 6): слушает Hero.WeaponsChanged и пишет
/// названия в подписи. Героя только читает. Без героя строка скрыта.
/// Значок — значок базы предмета с этим оружием (<see cref="ItemDatabaseDef.IconForWeapon"/>): герой знает только
/// WeaponDef, поэтому у именного оружия значок его базы. Без базы данных или без значка значка нет.
/// </summary>
public partial class WeaponSlotsBar : PanelContainer
{
    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    [Export] private Hero? _hero;

    /// <summary>Подписи слотов по порядку: слот 1, слот 2.</summary>
    [Export] private Godot.Collections.Array<Label> _slotLabels = new();

    /// <summary>Значки слотов по порядку, как подписи. Подкрашиваются цветом подписи.</summary>
    [Export] private Godot.Collections.Array<TextureRect> _slotIcons = new();

    /// <summary>База данных предметов: откуда брать значок оружия. Пусто — строка без значков.</summary>
    [Export] private ItemDatabaseDef? _itemDatabase;

    [Export] private Color _activeColor = new(1f, 0.85f, 0.4f);
    [Export] private Color _inactiveColor = new(0.65f, 0.65f, 0.65f);

    /// <summary>Название пустого слота.</summary>
    [Export] private string _emptyName = "—";

    // Герой, на чей сигнал строка подписана сейчас. Отдельно от _hero, как в ShieldBar: после выхода из дерева
    // подписки нет, а _hero помнит, к кому привязаться при возвращении.
    private Hero? _bound;

    // Шаблоны подписей из .tscn («{0}. {1}»: номер слота и название), код подставляет значения.
    private string[] _formats = System.Array.Empty<string>();

    /// <summary>Подпись слота (0 или 1) сейчас. Для проверок скриптом.</summary>
    public string GetSlotText(int slot) => slot >= 0 && slot < _slotLabels.Count ? _slotLabels[slot].Text : "";

    /// <summary>Значок слота (0 или 1) сейчас; <c>null</c> — значка нет. Для проверок скриптом.</summary>
    public Texture2D? GetSlotIcon(int slot) =>
        slot >= 0 && slot < _slotIcons.Count && _slotIcons[slot].Visible ? _slotIcons[slot].Texture : null;

    /// <summary>Какой слот выделен как оружие в руках; −1 — никакой. Для проверок скриптом.</summary>
    public int HighlightedSlot { get; private set; } = -1;

    /// <summary>Подключает героя из кода. Можно звать до и после добавления в дерево.</summary>
    public void Setup(Hero hero)
    {
        _hero = hero;
        if (IsNodeReady() && IsInsideTree())
            Bind(hero);
    }

    public override void _Ready()
    {
        _formats = new string[_slotLabels.Count];
        for (int i = 0; i < _slotLabels.Count; i++)
            _formats[i] = _slotLabels[i].Text;
        Visible = false;

        if (_hero != null)
            Bind(_hero);
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: подписка снята в _ExitTree, восстанавливаем. При первом входе это сделает _Ready.
        if (IsNodeReady() && _hero != null)
            Bind(_hero);
    }

    public override void _ExitTree()
    {
        // HUD может жить меньше героя: подписка += хранится в герое, и без отписки его сигнал позвал бы удалённый объект.
        Unbind();
    }

    private void Bind(Hero hero)
    {
        Unbind();
        _bound = hero;
        _bound.WeaponsChanged += Refresh;
        Refresh();
    }

    private void Unbind()
    {
        if (_bound != null && IsInstanceValid(_bound))
            _bound.WeaponsChanged -= Refresh;
        _bound = null;
    }

    // Перерисовка целиком по свойствам героя: сигнал без аргументов, два слота — это дёшево.
    private void Refresh()
    {
        if (_bound == null || !IsInstanceValid(_bound))
        {
            Visible = false;
            HighlightedSlot = -1;
            return;
        }

        Visible = true;
        HighlightedSlot = _bound.Weapon != null ? _bound.ActiveSlot : -1;
        for (int i = 0; i < _slotLabels.Count; i++)
        {
            // ?. и ?? — «если не null, взять поле, иначе запасное значение», как a ? a->b : c в C++.
            string? name = _bound.GetWeapon(i)?.Def?.DisplayName;
            if (string.IsNullOrEmpty(name))
                name = _bound.GetWeapon(i)?.Def?.Id ?? _emptyName;
            if (string.IsNullOrEmpty(name))
                name = _emptyName;

            Color color = i == HighlightedSlot ? _activeColor : _inactiveColor;
            Label label = _slotLabels[i];
            label.Text = string.Format(_formats[i], i + 1, name);
            label.AddThemeColorOverride("font_color", color);

            if (i < _slotIcons.Count)
            {
                WeaponDef? def = _bound.GetWeapon(i)?.Def;
                TextureRect icon = _slotIcons[i];
                icon.Texture = def != null ? _itemDatabase?.IconForWeapon(def) : null;
                icon.Visible = icon.Texture != null;
                icon.SelfModulate = color;
            }
        }
    }
}
