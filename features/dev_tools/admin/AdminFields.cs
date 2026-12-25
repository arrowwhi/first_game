using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Godot;

namespace Game.DevTools;

/// <summary>Вид строки карточки админки: как её показать и чем править.</summary>
public enum AdminFieldKind
{
    /// <summary>Заголовок: группа свойств, подресурс, массив.</summary>
    Header,
    Bool,
    Int,
    Float,
    /// <summary>Перечисление: выбор из списка подсказки <c>PropertyHint.Enum</c>.</summary>
    Enum,
    Text,
    MultilineText,
    /// <summary>Значение только для показа: ссылка на другой ресурс, вектор, словарь.</summary>
    ReadOnly,
    /// <summary>Строка — Id другого ресурса: выбор из списка существующих (<see cref="AdminField.Choices"/>).</summary>
    Choice,
}

/// <summary>
/// Одна строка карточки: подпись, значение и куда записать новое. Строит <see cref="AdminFields"/> по списку свойств
/// ресурса. Виджет карточки только читает строку (подпись, вид, значение) и сообщает о правке номером строки;
/// записывает в ресурс экран (<see cref="DataAdminScreen"/>) через <see cref="AdminFields.Apply"/>.
/// </summary>
public sealed class AdminField
{
    public AdminFieldKind Kind { get; init; }

    /// <summary>Подпись для человека: перевод имени свойства или само имя.</summary>
    public string Label { get; init; } = "";

    /// <summary>Имя свойства в ресурсе (подсказка при наведении); у заголовка группы пусто.</summary>
    public string Property { get; init; } = "";

    /// <summary>Глубина вложенности: 0 — свойство самого ресурса, 1 — подресурса и так далее.</summary>
    public int Depth { get; init; }

    /// <summary>Значение для показа и правки.</summary>
    public Variant Value { get; init; }

    /// <summary>Текст значения для строк только для показа и заголовков.</summary>
    public string Text { get; init; } = "";

    /// <summary>Пункты перечисления: подпись и число.</summary>
    public IReadOnlyList<(string Label, long Value)> EnumItems { get; init; } = Array.Empty<(string, long)>();

    /// <summary>Пункты выбора по Id: подпись и Id; пустой Id — «нет».</summary>
    public IReadOnlyList<(string Label, string Value)> Choices { get; init; } = Array.Empty<(string, string)>();

    /// <summary>Можно ли править на месте.</summary>
    public bool Editable { get; init; }

    // Куда писать: ресурс, свойство и номер элемента массива (−1 — само свойство). Виджет их не трогает.
    internal Resource? Target { get; init; }
    internal StringName? Name { get; init; }
    internal int Index { get; init; } = -1;
}

/// <summary>
/// Обобщённая карточка ресурса: строки строятся по <c>GetPropertyList()</c> — все свойства с флагом
/// <c>PROPERTY_USAGE_STORAGE</c>, то есть всё, что Godot пишет в <c>.tres</c>. Новое <c>[Export]</c>-поле или новый
/// класс <c>*Def</c> появляется в админке без правки её кода. Подписи — таблица <see cref="AdminLabels"/>.
/// <para>
/// Правятся на месте числа, флаги, перечисления и строки названий — у самого ресурса и у его подресурсов (своих,
/// без файла). Ссылка строкой Id (класс базы, стартовое оружие класса) — выбор из списка (<see cref="UseChoices"/>).
/// Ссылки на другие файлы показываются именем и только читаются; у ссылки на файл данных из самого
/// ресурса (оружие и щит базы, правила характеристик врага) под ней видны её числа. <c>Id</c> и строки-ссылки
/// на другие ресурсы по Id не правятся: на них ссылаются сохранения и другие данные.
/// </para>
/// </summary>
public static class AdminFields
{
    // Глубже карточка не раскрывает: подресурсы данных у нас не вкладываются больше чем на два уровня.
    private const int MaxDepth = 4;

    // Файл данных по ссылке раскрывается, только если строк у него немного (оружие базы, щит). Длинный общий файл
    // (правила характеристик врага — по пять строк на каждую из тринадцати характеристик) остаётся одной строкой.
    private const int MaxFileRows = 24;

    // Встроенные свойства Resource с флагом STORAGE: это не данные игры.
    private static readonly HashSet<string> BuiltIn = ["script", "resource_local_to_scene", "resource_name", "resource_path"];

    /// <summary>Сохраняемое свойство данных (не встроенное свойство <c>Resource</c>, не группа).</summary>
    public static bool IsDataProperty(Godot.Collections.Dictionary property)
    {
        var usage = (PropertyUsageFlags)property["usage"].AsInt64();
        return usage.HasFlag(PropertyUsageFlags.Storage) && !BuiltIn.Contains(property["name"].AsString());
    }

    /// <summary>Строки карточки ресурса.</summary>
    /// <param name="resource">Ресурс.</param>
    /// <param name="editable">Можно ли править значения (у ресурса админки — да, у таблицы добычи врага — нет).</param>
    public static List<AdminField> Build(Resource resource, bool editable)
    {
        var fields = new List<AdminField>();
        AddResource(fields, resource, editable, 0, new HashSet<Resource>(ReferenceEqualityComparer.Instance));
        return fields;
    }

    /// <summary>
    /// Заменяет строковые поля самого ресурса, в которых лежит Id другого ресурса, выбором из списка.
    /// </summary>
    /// <param name="fields">Строки карточки от <see cref="Build"/>; меняются на месте.</param>
    /// <param name="choicesOf">Пункты по имени свойства; <c>null</c> — поле остаётся текстом.</param>
    public static void UseChoices(List<AdminField> fields, Func<string, IReadOnlyList<(string Label, string Value)>?> choicesOf)
    {
        for (int i = 0; i < fields.Count; i++)
        {
            AdminField field = fields[i];
            if (field.Kind != AdminFieldKind.Text || field.Depth != 0 || !field.Editable
                || choicesOf(field.Property) is not { } choices)
                continue;
            fields[i] = new AdminField
            {
                Kind = AdminFieldKind.Choice, Target = field.Target, Name = field.Name, Index = field.Index,
                Label = field.Label, Property = field.Property, Depth = field.Depth, Value = field.Value,
                Editable = true, Choices = choices,
            };
        }
    }

    /// <summary>Записывает значение строки в её ресурс.</summary>
    public static void Apply(AdminField field, Variant value)
    {
        if (field.Target == null || field.Name == null)
            throw new InvalidOperationException($"Строка «{field.Label}» не правится.");
        if (field.Index >= 0)
        {
            // Массив свойства — общий объект Godot: запись элемента меняет сам ресурс.
            Godot.Collections.Array array = field.Target.Get(field.Name).AsGodotArray();
            array[field.Index] = value;
        }
        else
        {
            field.Target.Set(field.Name, value);
        }
    }

    /// <summary>
    /// Переносит значения (числа, флаги, строки) из <paramref name="from"/> в <paramref name="to"/>, вглубь по своим
    /// подресурсам; ссылки на другие файлы не трогает. Так «Отменить» возвращает копии админки значения с диска,
    /// не разрывая её связей с другими копиями. Структура у обоих одна: админка не меняет ни ссылок, ни длин массивов.
    /// </summary>
    public static void CopyValues(Resource from, Resource to)
    {
        foreach (Godot.Collections.Dictionary property in to.GetPropertyList())
        {
            if (!IsDataProperty(property))
                continue;
            StringName name = property["name"].AsStringName();
            Variant source = from.Get(name);
            Variant target = to.Get(name);
            switch (target.VariantType)
            {
                case Variant.Type.Object:
                    if (target.AsGodotObject() is Resource sub && AdminGraph.IsEmbedded(sub)
                        && source.AsGodotObject() is Resource subFrom)
                        CopyValues(subFrom, sub);
                    break;
                case Variant.Type.Array:
                    CopyArray(source.AsGodotArray(), target.AsGodotArray());
                    break;
                default:
                    if (source.VariantType != Variant.Type.Nil)
                        to.Set(name, source);
                    break;
            }
        }
    }

    private static void CopyArray(Godot.Collections.Array from, Godot.Collections.Array to)
    {
        for (int i = 0; i < Math.Min(from.Count, to.Count); i++)
        {
            if (to[i].AsGodotObject() is Resource sub)
            {
                if (AdminGraph.IsEmbedded(sub) && from[i].AsGodotObject() is Resource subFrom)
                    CopyValues(subFrom, sub);
            }
            else if (to[i].VariantType != Variant.Type.Object)
            {
                to[i] = from[i];
            }
        }
    }

    /// <summary>
    /// Одинаковы ли сохраняемые значения двух ресурсов: числа, строки, флаги — по записи Godot (<c>var_to_str</c>),
    /// свои подресурсы — вглубь, ссылки на файлы — по пути.
    /// </summary>
    public static bool SameValues(Resource a, Resource b)
    {
        foreach (Godot.Collections.Dictionary property in a.GetPropertyList())
        {
            if (!IsDataProperty(property))
                continue;
            StringName name = property["name"].AsStringName();
            if (!SameValue(a.Get(name), b.Get(name)))
                return false;
        }

        return true;
    }

    private static bool SameValue(Variant a, Variant b)
    {
        if (a.VariantType == Variant.Type.Array && b.VariantType == Variant.Type.Array)
        {
            Godot.Collections.Array x = a.AsGodotArray();
            Godot.Collections.Array y = b.AsGodotArray();
            return x.Count == y.Count && Enumerable.Range(0, x.Count).All(i => SameValue(x[i], y[i]));
        }

        if (a.VariantType == Variant.Type.Object || b.VariantType == Variant.Type.Object)
        {
            if (a.AsGodotObject() is not Resource x || b.AsGodotObject() is not Resource y)
                return a.AsGodotObject() == null && b.AsGodotObject() == null;
            return AdminGraph.IsEmbedded(x) ? AdminGraph.IsEmbedded(y) && SameValues(x, y) : x.ResourcePath == y.ResourcePath;
        }

        return GD.VarToStr(a) == GD.VarToStr(b);
    }

    /// <summary>Свой подресурс (без файла) с этим id раздела <c>.tres</c>; <c>null</c> — нет такого.</summary>
    public static Resource? FindEmbedded(Resource root, string sceneUniqueId)
    {
        if (sceneUniqueId == "")
            return null;
        var seen = new HashSet<Resource>(ReferenceEqualityComparer.Instance);
        return Find(root);

        Resource? Find(Resource resource)
        {
            if (!seen.Add(resource))
                return null;
            foreach (Godot.Collections.Dictionary property in resource.GetPropertyList())
            {
                if (!IsDataProperty(property))
                    continue;
                Variant value = resource.Get(property["name"].AsStringName());
                IEnumerable<Variant> values = value.VariantType == Variant.Type.Array ? value.AsGodotArray() : [value];
                foreach (Variant item in values)
                {
                    if (item.VariantType != Variant.Type.Object || item.AsGodotObject() is not Resource sub || !AdminGraph.IsEmbedded(sub))
                        continue;
                    if (sub.ResourceSceneUniqueId == sceneUniqueId)
                        return sub;
                    if (Find(sub) is { } deeper)
                        return deeper;
                }
            }

            return null;
        }
    }

    /// <summary>Короткое имя ресурса для строки ссылки: Id, если он есть, иначе имя файла.</summary>
    public static string NameOf(Resource? resource)
    {
        if (resource == null)
            return "пусто";
        string id = resource.Get("Id").VariantType == Variant.Type.String ? resource.Get("Id").AsString() : "";
        string file = resource.ResourcePath.GetFile();
        if (AdminGraph.IsEmbedded(resource))
            return id != "" ? id : TypeOf(resource);
        return id != "" && id != file.GetBaseName() ? $"{id} ({file})" : file;
    }

    /// <summary>Имя класса ресурса: класс скрипта C# (<c>WeaponDef</c>) или встроенный тип Godot.</summary>
    public static string TypeOf(GodotObject value) =>
        value.GetScript().AsGodotObject() is Script script && script.GetGlobalName() != ""
            ? script.GetGlobalName().ToString()
            : value.GetClass();

    private static void AddResource(List<AdminField> fields, Resource resource, bool editable, int depth,
        HashSet<Resource> path)
    {
        // Защита от круговых ссылок: ресурс уже раскрыт выше по этой ветке.
        if (!path.Add(resource))
            return;

        foreach (Godot.Collections.Dictionary property in BaseClassFirst(resource.GetPropertyList()))
        {
            var usage = (PropertyUsageFlags)property["usage"].AsInt64();
            string name = property["name"].AsString();
            // Группа [ExportGroup] — заголовок; встроенная группа Resource («resource_») — нет.
            if (usage.HasFlag(PropertyUsageFlags.Group) && property["hint_string"].AsString() != "resource_")
            {
                fields.Add(new AdminField { Kind = AdminFieldKind.Header, Label = name, Depth = depth });
                continue;
            }

            if (!IsDataProperty(property))
                continue;
            AddProperty(fields, resource, property, editable, depth, path);
        }

        path.Remove(resource);
    }

    // GetPropertyList идёт от класса скрипта к базовым (у FireballDef сначала урон и радиус, потом Id и название
    // из AbilityDef); классы разделены записями с флагом Category. Карточка показывает базовый класс первым.
    private static IEnumerable<Godot.Collections.Dictionary> BaseClassFirst(Godot.Collections.Array<Godot.Collections.Dictionary> list)
    {
        var chunks = new List<List<Godot.Collections.Dictionary>> { new() };
        foreach (Godot.Collections.Dictionary property in list)
        {
            if (((PropertyUsageFlags)property["usage"].AsInt64()).HasFlag(PropertyUsageFlags.Category))
                chunks.Add(new List<Godot.Collections.Dictionary>());
            else
                chunks[^1].Add(property);
        }

        chunks.Reverse();
        return chunks.SelectMany(c => c);
    }

    private static void AddProperty(List<AdminField> fields, Resource owner, Godot.Collections.Dictionary property,
        bool editable, int depth, HashSet<Resource> path)
    {
        var name = property["name"].AsStringName();
        string label = AdminLabels.Property(name);
        Variant value = owner.Get(name);
        if (value.VariantType == Variant.Type.Array)
        {
            Godot.Collections.Array array = value.AsGodotArray();
            fields.Add(new AdminField
            {
                Kind = AdminFieldKind.Header, Label = label, Property = name, Depth = depth,
                Text = $"элементов: {array.Count}",
            });
            for (int i = 0; i < array.Count; i++)
                AddValue(fields, owner, name, i, $"{i + 1}.", array[i], property, editable, depth + 1, path);
            return;
        }

        AddValue(fields, owner, name, -1, label, value, property, editable, depth, path);
    }

    // Одно значение: свойства (index −1) или элемента массива. У элемента массива подсказка свойства — про массив,
    // поэтому перечисления в массивах показываются числом.
    private static void AddValue(List<AdminField> fields, Resource owner, StringName name, int index, string label,
        Variant value, Godot.Collections.Dictionary property, bool editable, int depth, HashSet<Resource> path)
    {
        var hint = (PropertyHint)property["hint"].AsInt64();
        string hintString = property["hint_string"].AsString();
        bool canEdit = editable && !AdminLabels.IsLocked(name);
        switch (value.VariantType)
        {
            case Variant.Type.Bool:
                fields.Add(Field(AdminFieldKind.Bool, owner, name, index, label, depth, value, canEdit));
                return;
            case Variant.Type.Int when index < 0 && hint == PropertyHint.Enum:
                fields.Add(new AdminField
                {
                    Kind = AdminFieldKind.Enum, Target = owner, Name = name, Index = index, Label = label,
                    Property = name, Depth = depth, Value = value, Editable = canEdit,
                    EnumItems = ParseEnum(hintString, value.AsInt64()),
                });
                return;
            case Variant.Type.Int:
                fields.Add(Field(AdminFieldKind.Int, owner, name, index, label, depth, value, canEdit));
                return;
            case Variant.Type.Float:
                fields.Add(Field(AdminFieldKind.Float, owner, name, index, label, depth, value, canEdit));
                return;
            case Variant.Type.String or Variant.Type.StringName:
                AdminFieldKind kind = index < 0 && hint == PropertyHint.MultilineText
                    ? AdminFieldKind.MultilineText
                    : AdminFieldKind.Text;
                fields.Add(Field(kind, owner, name, index, label, depth, value.AsString(), canEdit));
                return;
            case Variant.Type.Object:
                AddReference(fields, value.AsGodotObject(), label, name, editable, depth, path);
                return;
            default:
                fields.Add(new AdminField
                {
                    Kind = AdminFieldKind.ReadOnly, Label = label, Property = name, Depth = depth,
                    Text = value.VariantType == Variant.Type.Nil ? "пусто" : value.ToString(),
                });
                return;
        }
    }

    // Ссылка на ресурс. Свой подресурс раскрывается и правится; файл данных из самого ресурса раскрывается только
    // для чтения; остальное (сцены, текстуры, глубже первого уровня) — одна строка с именем.
    private static void AddReference(List<AdminField> fields, GodotObject? target, string label, string property,
        bool editable, int depth, HashSet<Resource> path)
    {
        if (target is not Resource resource)
        {
            fields.Add(new AdminField
            {
                Kind = AdminFieldKind.ReadOnly, Label = label, Property = property, Depth = depth,
                Text = target == null ? "пусто" : TypeOf(target),
            });
            return;
        }

        bool embedded = AdminGraph.IsEmbedded(resource);
        bool expandFile = !embedded && depth == 0 && AdminGraph.IsDataFile(resource.ResourcePath);
        string text = embedded
            ? TypeOf(resource)
            : $"{NameOf(resource)} — {TypeOf(resource)}, только чтение";
        bool expand = (embedded || expandFile) && depth < MaxDepth;
        var rows = new List<AdminField>();
        if (expand)
            AddResource(rows, resource, editable && embedded, depth + 1, path);
        if (expandFile && rows.Count > MaxFileRows)
        {
            expand = false;
            text += $", строк: {rows.Count} — смотрите сам файл";
        }

        fields.Add(new AdminField
        {
            Kind = expand ? AdminFieldKind.Header : AdminFieldKind.ReadOnly,
            Label = label, Property = property, Depth = depth, Text = text,
        });
        if (expand)
            fields.AddRange(rows);
    }

    private static AdminField Field(AdminFieldKind kind, Resource owner, StringName name, int index, string label,
        int depth, Variant value, bool editable) => new()
    {
        Kind = kind, Target = owner, Name = name, Index = index, Label = label, Property = name, Depth = depth,
        Value = value, Editable = editable,
    };

    // «Common:1,Uncommon:2» → пункты; число без «:N» — по порядку, как в редакторе Godot. Число из файла, которого
    // нет в подсказке, добавляется отдельным пунктом: иначе список показал бы чужое значение.
    private static List<(string, long)> ParseEnum(string hintString, long current)
    {
        var items = new List<(string, long)>();
        long next = 0;
        foreach (string part in hintString.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string text = part.Trim();
            long number = next;
            int colon = text.LastIndexOf(':');
            if (colon >= 0 && long.TryParse(text[(colon + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed))
            {
                number = parsed;
                text = text[..colon];
            }

            items.Add(($"{AdminLabels.EnumValue(text)} ({number})", number));
            next = number + 1;
        }

        if (!items.Exists(i => i.Item2 == current))
            items.Add(($"{current} — нет в списке", current));
        return items;
    }
}
