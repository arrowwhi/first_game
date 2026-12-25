using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Карточка ресурса в админке: строка на каждое сохраняемое свойство (<see cref="AdminField"/>), с отступом
/// по вложенности. Виджет (CLAUDE.md, «Интерфейс», 3): строки получает от экрана, ресурс не трогает, о правке
/// сообщает сигналом <see cref="FieldEdited"/> с номером строки и новым значением. Редактор строки называется
/// <c>Field&lt;номер&gt;</c>: так его находит сценарий проверки.
/// </summary>
public partial class AdminCard : VBoxContainer
{
    /// <summary>Игрок изменил значение строки <paramref name="index"/>.</summary>
    [Signal] public delegate void FieldEditedEventHandler(int index, Variant value);

    /// <summary>Отступ на один уровень вложенности, px.</summary>
    [Export] private int _indent = 18;

    /// <summary>Ширина колонки подписей, px.</summary>
    [Export] private int _labelWidth = 250;

    private static readonly Color HeaderColor = new(0.95f, 0.82f, 0.55f);
    private static readonly Color ReadOnlyColor = new(0.7f, 0.7f, 0.72f);
    private static readonly Color BadColor = new(1f, 0.45f, 0.4f);

    /// <summary>Сколько строк показано. Для проверок скриптом.</summary>
    public int FieldCount { get; private set; }

    // Номер показа строк. Редактор старых строк при удалении может прислать уход фокуса — его правка отбрасывается.
    private int _generation;

    /// <summary>
    /// Подтверждает неподтверждённый ввод в поле карточки (снимает с него фокус): экран зовёт это до того, как
    /// сменить показанный ресурс, чтобы правка пришла к прежнему ресурсу.
    /// </summary>
    public void CommitPending()
    {
        if (IsInsideTree() && GetViewport().GuiGetFocusOwner() is { } focus && IsAncestorOf(focus))
            focus.ReleaseFocus();
    }

    /// <summary>Заменяет строки карточки.</summary>
    public void ShowFields(IReadOnlyList<AdminField> fields)
    {
        _generation++;
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        for (int i = 0; i < fields.Count; i++)
            AddChild(Row(i, fields[i]));
        FieldCount = fields.Count;
    }

    private Control Row(int index, AdminField field)
    {
        var row = new HBoxContainer { Name = $"Row{index}" };
        row.AddThemeConstantOverride("separation", 8);
        var label = new Label
        {
            Text = field.Label,
            TooltipText = field.Property,
            CustomMinimumSize = new Vector2(_labelWidth - field.Depth * _indent, 0),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = MouseFilterEnum.Pass,
        };
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", field.Depth * _indent);
        margin.AddChild(label);
        row.AddChild(margin);

        Control editor = Editor(index, field);
        editor.Name = $"Field{index}";
        editor.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(editor);
        if (field.Kind is AdminFieldKind.Header)
            label.AddThemeColorOverride("font_color", HeaderColor);
        return row;
    }

    private Control Editor(int index, AdminField field)
    {
        int gen = _generation;
        switch (field.Kind)
        {
            case AdminFieldKind.Bool:
            {
                var box = new CheckBox { ButtonPressed = field.Value.AsBool(), Disabled = !field.Editable };
                box.Toggled += on => Emit(gen, index, on);
                return box;
            }
            case AdminFieldKind.Int:
            {
                var spin = new SpinBox
                {
                    MinValue = -1_000_000_000, MaxValue = 1_000_000_000, Step = 1, Rounded = true,
                    Editable = field.Editable, SelectAllOnFocus = true,
                };
                spin.SetValueNoSignal(field.Value.AsInt64());
                spin.ValueChanged += v => Emit(gen, index, (long)v);
                return spin;
            }
            case AdminFieldKind.Float:
                return NumberEdit(index, field);
            case AdminFieldKind.Enum:
            {
                var options = new OptionButton { Disabled = !field.Editable, FitToLongestItem = false };
                foreach ((string text, long value) in field.EnumItems)
                {
                    options.AddItem(text, (int)value);
                    if (value == field.Value.AsInt64())
                        options.Select(options.ItemCount - 1);
                }

                options.ItemSelected += i => Emit(gen, index, (long)options.GetItemId((int)i));
                return options;
            }
            case AdminFieldKind.Choice:
            {
                // Название с Id бывает длиннее колонки: лишнее обрезается, иначе строка раздвинет весь экран.
                var options = new OptionButton
                {
                    Disabled = !field.Editable, FitToLongestItem = false,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                };
                foreach ((string text, string value) in field.Choices)
                {
                    options.AddItem(text);
                    options.SetItemMetadata(options.ItemCount - 1, value);
                    if (value == field.Value.AsString())
                        options.Select(options.ItemCount - 1);
                }

                options.ItemSelected += i => Emit(gen, index, options.GetItemMetadata((int)i));
                return options;
            }
            case AdminFieldKind.Text:
                return LineField(index, field);
            case AdminFieldKind.MultilineText:
            {
                var text = new TextEdit
                {
                    Text = field.Value.AsString(), Editable = field.Editable,
                    CustomMinimumSize = new Vector2(0, 72), WrapMode = TextEdit.LineWrappingMode.Boundary,
                };
                // Многострочный текст подтверждается уходом фокуса: Enter в нём — новая строка.
                text.FocusExited += () =>
                {
                    if (text.Text != field.Value.AsString())
                        Emit(gen, index, text.Text);
                };
                return text;
            }
            default:
            {
                var value = new Label
                {
                    Text = field.Text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    MouseFilter = MouseFilterEnum.Pass, TooltipText = field.Property,
                };
                if (field.Kind == AdminFieldKind.ReadOnly)
                    value.AddThemeColorOverride("font_color", ReadOnlyColor);
                return value;
            }
        }
    }

    // Строка: подтверждается Enter или уходом фокуса; без изменений сигнала нет.
    private Control LineField(int index, AdminField field)
    {
        int gen = _generation;
        string shown = field.Value.AsString();
        var edit = new LineEdit { Text = shown, Editable = field.Editable };
        void Commit()
        {
            if (edit.Text == shown)
                return;
            shown = edit.Text;
            Emit(gen, index, edit.Text);
        }

        edit.TextSubmitted += _ => Commit();
        edit.FocusExited += Commit;
        return edit;
    }

    // Число с плавающей точкой — полем ввода, а не SpinBox: SpinBox округляет значение до своего шага. Принимается
    // и точка, и запятая; не число — поле краснеет и возвращает прежнее значение.
    private Control NumberEdit(int index, AdminField field)
    {
        int gen = _generation;
        float current = (float)field.Value.AsDouble();
        var edit = new LineEdit { Text = Format(current), Editable = field.Editable, SelectAllOnFocus = true };
        void Commit()
        {
            string text = edit.Text.Trim().Replace(',', '.');
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || !float.IsFinite(value))
            {
                edit.AddThemeColorOverride("font_color", BadColor);
                edit.Text = Format(current);
                return;
            }

            edit.RemoveThemeColorOverride("font_color");
            if (value == current)
                return;
            current = value;
            edit.Text = Format(value);
            Emit(gen, index, value);
        }

        edit.TextSubmitted += _ => Commit();
        edit.FocusExited += Commit;
        return edit;
    }

    private void Emit(int generation, int index, Variant value)
    {
        if (generation == _generation)
            EmitSignalFieldEdited(index, value);
    }

    /// <summary>Число так, как оно записано бы в .tres: кратчайшая запись float, точка — разделитель.</summary>
    public static string Format(float value) => value.ToString(CultureInfo.InvariantCulture);
}
