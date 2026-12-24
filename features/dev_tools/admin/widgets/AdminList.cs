using System;
using System.Collections.Generic;
using Godot;

namespace Game.DevTools;

/// <summary>Строка списка админки для показа: ключ, текст, номер вида для фильтра и текст для поиска.</summary>
public readonly record struct AdminRow(string Key, string Text, int Kind, string Search);

/// <summary>
/// Список ресурсов одной вкладки админки: поиск по названию и Id, фильтр по виду, список строк. Виджет
/// (CLAUDE.md, «Интерфейс», 3): строки получает от экрана, фильтрует только показ и сообщает о выборе строки
/// сигналом <see cref="RowSelected"/>.
/// </summary>
public partial class AdminList : VBoxContainer
{
    /// <summary>Игрок выбрал строку: ключ строки (путь файла ресурса).</summary>
    [Signal] public delegate void RowSelectedEventHandler(string key);

    [Export] private LineEdit _search = null!;
    [Export] private OptionButton _kind = null!;
    [Export] private ItemList _list = null!;

    private IReadOnlyList<AdminRow> _rows = Array.Empty<AdminRow>();
    private readonly List<AdminRow> _shown = new();
    private string? _selected;

    /// <summary>Ключи показанных строк по порядку. Для проверок скриптом.</summary>
    public string[] ShownKeys => _shown.ConvertAll(r => r.Key).ToArray();

    /// <summary>Поле поиска. Для проверок скриптом.</summary>
    public LineEdit Search => _search;

    /// <summary>Фильтр вида. Для проверок скриптом.</summary>
    public OptionButton KindFilter => _kind;

    public override void _Ready()
    {
        // Дети виджета живут столько же, сколько он: отписка не нужна.
        _search.TextChanged += _ => Refilter();
        _kind.ItemSelected += _ => Refilter();
        _list.ItemSelected += OnItemSelected;
    }

    /// <summary>Пункты фильтра вида; пункт 0 — «все».</summary>
    public void SetKinds(IReadOnlyList<string> kinds)
    {
        _kind.Clear();
        foreach (string kind in kinds)
            _kind.AddItem(kind);
        _kind.Select(0);
    }

    /// <summary>Показывает строки (фильтр и поиск остаются) и отмечает выбранную, если она видна.</summary>
    public void ShowRows(IReadOnlyList<AdminRow> rows, string? selected)
    {
        _rows = rows;
        _selected = selected;
        Refilter();
    }

    /// <summary>Фокус на поле поиска: с него начинается работа с клавиатуры.</summary>
    public void FocusSearch() => _search.GrabFocus();

    private void Refilter()
    {
        string query = _search.Text.Trim();
        int kind = Math.Max(0, _kind.Selected);
        _shown.Clear();
        _list.Clear();
        foreach (AdminRow row in _rows)
        {
            if (kind != 0 && row.Kind != kind)
                continue;
            if (query != "" && !row.Search.Contains(query, StringComparison.OrdinalIgnoreCase))
                continue;
            _shown.Add(row);
            int index = _list.AddItem(row.Text);
            if (row.Key == _selected)
                _list.Select(index);
        }
    }

    private void OnItemSelected(long index)
    {
        if (index < 0 || index >= _shown.Count)
            return;
        _selected = _shown[(int)index].Key;
        EmitSignalRowSelected(_selected);
    }
}
