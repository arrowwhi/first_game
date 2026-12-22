using System.Collections.Generic;
using Godot;

namespace Game.Hud;

/// <summary>
/// Значки действующих усилений: название вида и сколько секунд осталось. Виджет только показывает: о начале
/// (с длительностью) и о конце усиления ему сообщает презентер <see cref="HudRoot"/>, а секунды он отсчитывает сам,
/// чтобы не опрашивать модель каждый кадр. Конец всегда приходит отдельным вызовом <see cref="HideBuff"/>.
/// </summary>
public partial class BuffIcons : HBoxContainer
{
    /// <summary>Шаблон значка: {0} — название вида, {1} — секунды.</summary>
    [Export] private string _format = "{0}: {1:0} с";

    /// <summary>Названия видов по числу BuffKind − 1. Строки интерфейса.</summary>
    [Export] private string[] _kindNames = ["Двойной урон", "Скорость"];

    /// <summary>Цвет значка по числу BuffKind − 1.</summary>
    [Export] private Color[] _kindColors = [new(1f, 0.5f, 0.2f), new(0.3f, 0.95f, 1f)];

    [Export] private int _fontSize = 18;

    // Значок и оставшееся время по числу вида. SortedDictionary — как std::map: значки по порядку видов.
    private readonly SortedDictionary<int, (Label Label, float TimeLeft)> _icons = new();

    /// <summary>Сколько значков видно. Для проверок скриптом.</summary>
    public int ShownCount => _icons.Count;

    /// <summary>Текст значка вида <paramref name="kind"/>; пусто — значка нет. Для проверок скриптом.</summary>
    public string GetIconText(int kind) => _icons.TryGetValue(kind, out var icon) ? icon.Label.Text : "";

    public override void _Process(double delta)
    {
        // Копия ключей: значения меняются во время обхода.
        foreach (int kind in new List<int>(_icons.Keys))
        {
            (Label label, float timeLeft) = _icons[kind];
            timeLeft = Mathf.Max(timeLeft - (float)delta, 0f);
            _icons[kind] = (label, timeLeft);
            label.Text = Format(kind, timeLeft);
        }
    }

    /// <summary>Показывает значок вида <paramref name="kind"/> с отсчётом от <paramref name="duration"/> секунд; есть — заводит отсчёт заново.</summary>
    public void ShowBuff(int kind, float duration)
    {
        if (!_icons.TryGetValue(kind, out var icon))
        {
            var label = new Label { Name = $"Buff{kind}" };
            label.AddThemeFontSizeOverride("font_size", _fontSize);
            label.AddThemeConstantOverride("outline_size", 5);
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            int index = kind - 1;
            if (index >= 0 && index < _kindColors.Length)
                label.AddThemeColorOverride("font_color", _kindColors[index]);
            AddChild(label);
            icon = (label, duration);
        }

        _icons[kind] = (icon.Label, duration);
        icon.Label.Text = Format(kind, duration);
        // Значки по порядку видов: перемещаем узел на место по номеру в отсортированном словаре.
        int position = 0;
        foreach (int key in _icons.Keys)
        {
            if (key == kind)
                break;
            position++;
        }
        MoveChild(icon.Label, position);
    }

    /// <summary>Убирает значок вида <paramref name="kind"/>, если он есть.</summary>
    public void HideBuff(int kind)
    {
        if (!_icons.Remove(kind, out var icon))
            return;
        icon.Label.QueueFree();
    }

    private string Format(int kind, float timeLeft)
    {
        int index = kind - 1;
        string name = index >= 0 && index < _kindNames.Length ? _kindNames[index] : kind.ToString();
        // Секунды вверх: «1 с», пока не кончилось, а не «0 с».
        return string.Format(_format, name, Mathf.Ceil(timeLeft));
    }
}
