using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Game.DevTools;

/// <summary>
/// Читаемый дифф записи <c>.tres</c>. <c>ResourceSaver</c> пишет файл по-своему: выбрасывает поля, равные значению
/// по умолчанию в коде (<c>MoveSpeed = 5.0</c> у скелета), и ставит поля в порядке списка свойств класса, а не
/// в порядке файла. Файлы <c>data/</c> написаны вручную и хранят такие значения явно: запись «как есть» дала бы
/// в каждом файле дифф без единой правки, а числа баланса молча стали бы зависеть от умолчаний в коде.
/// <para>
/// Поэтому за основу берётся прежний текст файла, а из нового берутся только изменённые значения: изменённое поле
/// заменяется на месте, новое дописывается в конец своего раздела, выброшенное как равное умолчанию остаётся
/// строкой — со старым значением, если оно не менялось, или с текущим (его даёт <c>missing</c>). Новые
/// внешние ссылки (копия дописана в список) встают после прежних. Если разделы разные или прежняя ссылка пропала
/// (новый файл, другие id), склейки нет: остаётся текст движка.
/// </para>
/// </summary>
public static class TresText
{
    /// <summary>Свойство раздела: имя, сырой текст (одна или несколько строк) и значение после « = ».</summary>
    private sealed record Entry(string Key, string Raw, string Value);

    /// <summary>Раздел файла: строка заголовка (<c>[resource]</c>, <c>[sub_resource …]</c>) и его свойства.</summary>
    private sealed class Section
    {
        public string Header = "";
        public readonly List<Entry> Entries = new();
        // Строки раздела по порядку: свойство (номер в Entries) или прочая строка (пустая, комментарий).
        public readonly List<(int Entry, string Line)> Lines = new();
    }

    private sealed class Parsed
    {
        public readonly List<string> Preamble = new();  // всё до первого раздела: [gd_resource …] и [ext_resource …]
        public readonly List<Section> Sections = new();
    }

    /// <summary>
    /// Склеивает прежний текст файла с текстом записи движка.
    /// </summary>
    /// <param name="oldText">Текст файла до записи.</param>
    /// <param name="savedText">Текст, который записал <c>ResourceSaver</c>.</param>
    /// <param name="missing">
    /// Для поля, которое есть в прежнем тексте и выброшено движком: (номер раздела, заголовок, имя, прежнее значение)
    /// → новая строка значения или <c>null</c>, если прежнее значение верно.
    /// </param>
    /// <returns>Склеенный текст или <paramref name="savedText"/>, если склеить нельзя.</returns>
    public static string Merge(string oldText, string savedText, Func<int, string, string, string, string?> missing)
    {
        Parsed old = Parse(oldText);
        Parsed saved = Parse(savedText);
        if (!SameShape(old, saved))
            return savedText;

        var output = new StringBuilder();
        HashSet<string> oldHead = old.Preamble.ToHashSet();
        List<string> newRefs = saved.Preamble.Where(l => l.StartsWith(ExtResource) && !oldHead.Contains(l)).ToList();
        int lastRef = old.Preamble.FindLastIndex(l => l.StartsWith(ExtResource));
        for (int i = 0; i < old.Preamble.Count; i++)
        {
            output.Append(old.Preamble[i]).Append('\n');
            if (i == lastRef)
                foreach (string line in newRefs)
                    output.Append(line).Append('\n');
        }

        for (int s = 0; s < old.Sections.Count; s++)
        {
            Section before = old.Sections[s];
            Section after = saved.Sections[s];
            Dictionary<string, Entry> afterByKey = after.Entries.ToDictionary(e => e.Key);
            var oldKeys = new HashSet<string>(before.Entries.Select(e => e.Key));
            List<Entry> added = after.Entries.Where(e => !oldKeys.Contains(e.Key)).ToList();
            int lastEntryLine = before.Lines.FindLastIndex(l => l.Entry >= 0);

            output.Append(before.Header).Append('\n');
            for (int i = 0; i < before.Lines.Count; i++)
            {
                (int index, string line) = before.Lines[i];
                if (index < 0)
                {
                    output.Append(line).Append('\n');
                }
                else
                {
                    Entry entry = before.Entries[index];
                    if (afterByKey.TryGetValue(entry.Key, out Entry? now))
                        output.Append(now.Value == entry.Value ? entry.Raw : now.Raw).Append('\n');
                    else if (missing(s, before.Header, entry.Key, entry.Value) is { } value)
                        output.Append(entry.Key).Append(" = ").Append(value).Append('\n');
                    else
                        output.Append(entry.Raw).Append('\n');
                }

                // Новые поля — сразу после последнего поля раздела (до пустой строки перед следующим разделом).
                if (i == lastEntryLine)
                    foreach (Entry entry in added)
                        output.Append(entry.Raw).Append('\n');
            }

            if (lastEntryLine < 0)
                foreach (Entry entry in added)
                    output.Append(entry.Raw).Append('\n');
        }

        string text = output.ToString();
        // Конец файла — как в прежнем тексте: Parse разбивает по '\n', последняя пустая строка — признак '\n' в конце.
        return oldText.EndsWith('\n') ? text.TrimEnd('\n') + "\n" : text.TrimEnd('\n');
    }

    private const string ExtResource = "[ext_resource";

    // Одинаковое устройство: те же заголовки разделов и те же строки до них (без учёта порядка внешних ссылок);
    // в новом тексте внешних ссылок может быть больше, но не меньше.
    private static bool SameShape(Parsed old, Parsed saved)
    {
        if (old.Sections.Count != saved.Sections.Count)
            return false;
        for (int i = 0; i < old.Sections.Count; i++)
        {
            if (old.Sections[i].Header != saved.Sections[i].Header)
                return false;
        }

        static HashSet<string> Head(Parsed p) => p.Preamble.Where(l => l.Trim() != "").ToHashSet();
        HashSet<string> before = Head(old);
        HashSet<string> after = Head(saved);
        return before.IsSubsetOf(after)
               && (before.Count == after.Count || before.Any(l => l.StartsWith(ExtResource)))
               && after.All(l => before.Contains(l) || l.StartsWith(ExtResource));
    }

    private static Parsed Parse(string text)
    {
        var parsed = new Parsed();
        string[] lines = text.Replace("\r\n", "\n").Split('\n');
        if (lines.Length > 0 && lines[^1] == "")
            lines = lines[..^1];
        Section? section = null;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            bool isHeader = line.StartsWith('[') && !line.StartsWith("[ext_resource") && !line.StartsWith("[gd_resource");
            if (isHeader && (section != null || IsSectionHeader(line)))
            {
                section = new Section { Header = line };
                parsed.Sections.Add(section);
                continue;
            }

            if (section == null)
            {
                parsed.Preamble.Add(line);
                continue;
            }

            int eq = line.IndexOf(" = ", StringComparison.Ordinal);
            if (eq > 0 && IsKey(line[..eq]))
            {
                // Значение может идти на нескольких строках: строка с переводом строки, массив, словарь.
                var raw = new StringBuilder(line);
                while (!IsComplete(raw.ToString()[(eq + 3)..]) && i + 1 < lines.Length)
                    raw.Append('\n').Append(lines[++i]);
                string rawText = raw.ToString();
                section.Entries.Add(new Entry(line[..eq], rawText, rawText[(eq + 3)..]));
                section.Lines.Add((section.Entries.Count - 1, ""));
            }
            else
            {
                section.Lines.Add((-1, line));
            }
        }

        return parsed;
    }

    private static bool IsSectionHeader(string line) => line.StartsWith("[resource") || line.StartsWith("[sub_resource");

    private static bool IsKey(string key) =>
        key.Length > 0 && key.All(c => char.IsLetterOrDigit(c) || c is '_' or '/' or ':');

    // Значение закончено: строки закрыты, скобки сбалансированы.
    private static bool IsComplete(string value)
    {
        bool inString = false;
        int depth = 0;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (inString)
            {
                if (c == '\\')
                    i++;
                else if (c == '"')
                    inString = false;
                continue;
            }

            switch (c)
            {
                case '"':
                    inString = true;
                    break;
                case '[' or '{' or '(':
                    depth++;
                    break;
                case ']' or '}' or ')':
                    depth--;
                    break;
            }
        }

        return !inString && depth <= 0;
    }
}
