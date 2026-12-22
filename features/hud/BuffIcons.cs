using System.Collections.Generic;
using Godot;

namespace Game.Hud;

/// <summary>
/// Значки действующих усилений: название вида и сколько секунд осталось. Виджет только показывает и своего отсчёта
/// времени не ведёт: время считает модель (LootController), а презентер <see cref="HudRoot"/> каждый кадр передаёт
/// виджету оставшиеся секунды через <see cref="SetTimeLeft"/>. Так на паузе дерева (HUD работает и на паузе)
/// значок стоит вместе с таймером модели. О начале и конце усиления сообщают <see cref="ShowBuff"/> и <see cref="HideBuff"/>.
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

    // Значок по числу вида. SortedDictionary — как std::map: значки по порядку видов.
    private readonly SortedDictionary<int, Label> _icons = new();

    /// <summary>Сколько значков видно. Для проверок скриптом.</summary>
    public int ShownCount => _icons.Count;

    /// <summary>Текст значка вида <paramref name="kind"/>; пусто — значка нет. Для проверок скриптом.</summary>
    public string GetIconText(int kind) => _icons.TryGetValue(kind, out Label? label) ? label.Text : "";

    /// <summary>Виды, у которых сейчас есть значок, по возрастанию числа: их время презентер берёт у модели.</summary>
    public IReadOnlyCollection<int> ShownKinds => _icons.Keys;

    /// <summary>Показывает значок вида <paramref name="kind"/> с <paramref name="timeLeft"/> секундами; значок уже есть — обновляет число.</summary>
    public void ShowBuff(int kind, float timeLeft)
    {
        if (!_icons.TryGetValue(kind, out Label? label))
        {
            label = new Label { Name = $"Buff{kind}" };
            label.AddThemeFontSizeOverride("font_size", _fontSize);
            label.AddThemeConstantOverride("outline_size", 5);
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            int index = kind - 1;
            if (index >= 0 && index < _kindColors.Length)
                label.AddThemeColorOverride("font_color", _kindColors[index]);
            AddChild(label);
            _icons[kind] = label;
        }

        label.Text = Format(kind, timeLeft);
        // Значки по порядку видов: перемещаем узел на место по номеру в отсортированном словаре.
        int position = 0;
        foreach (int key in _icons.Keys)
        {
            if (key == kind)
                break;
            position++;
        }
        MoveChild(label, position);
    }

    /// <summary>Пишет в значок вида <paramref name="kind"/> оставшиеся секунды; значка нет — ничего не делает.</summary>
    public void SetTimeLeft(int kind, float timeLeft)
    {
        if (_icons.TryGetValue(kind, out Label? label))
            label.Text = Format(kind, timeLeft);
    }

    /// <summary>Убирает значок вида <paramref name="kind"/>, если он есть.</summary>
    public void HideBuff(int kind)
    {
        if (!_icons.Remove(kind, out Label? label))
            return;
        label.QueueFree();
    }

    private string Format(int kind, float timeLeft)
    {
        int index = kind - 1;
        string name = index >= 0 && index < _kindNames.Length ? _kindNames[index] : kind.ToString();
        // Секунды вверх: «1 с», пока не кончилось, а не «0 с».
        return string.Format(_format, name, Mathf.Ceil(Mathf.Max(timeLeft, 0f)));
    }
}
