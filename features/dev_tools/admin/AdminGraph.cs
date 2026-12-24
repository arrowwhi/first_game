using System.Collections.Generic;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Своя копия файлов данных для админки (<see cref="DataAdminScreen"/>): каждый <c>.tres</c> из <c>res://data/</c>
/// загружен мимо кеша ресурсов, один раз, и все ссылки между такими файлами ведут на копии этого же графа.
/// Поэтому правка копии не видна игре, пока её не записали, а у копий те же связи, что у настоящих ресурсов
/// (именной предмет ссылается на ту же базу, что стоит в списке баз).
/// <para>
/// Почему не <c>CacheMode.IgnoreDeep</c>: он грузит каждую ссылку отдельным объектом, и связи рвутся. Здесь файл
/// грузится с <c>CacheMode.Ignore</c> (сам ресурс и его подресурсы — новые объекты, зависимости — из кеша),
/// а затем ссылки на файлы данных подменяются копиями графа. Ссылки на сцены, текстуры и скрипты остаются общими:
/// админка их не меняет. Номера <c>ext_resource</c>, которые загрузчик запомнил на кешированной зависимости,
/// переносятся на копию (<see cref="Resource.SetIdForPath"/>): запись файла сохраняет прежние номера, и повторная
/// запись без правок не даёт диффа.
/// </para>
/// Обычный объект C#, не узел: живёт, пока его держит экран админки.
/// </summary>
public sealed class AdminGraph
{
    /// <summary>Папка файлов данных: только они попадают в граф копиями.</summary>
    public const string DataRoot = "res://data/";

    private readonly Dictionary<string, Resource> _byPath = new();

    /// <summary>Файл данных: <c>.tres</c> внутри <see cref="DataRoot"/>, не подресурс.</summary>
    public static bool IsDataFile(string? path) =>
        path != null && path.StartsWith(DataRoot) && path.EndsWith(".tres") && !path.Contains("::");

    /// <summary>Подресурс без своего файла: пустой путь или путь вида <c>файл.tres::id</c>.</summary>
    public static bool IsEmbedded(Resource resource) =>
        resource.ResourcePath == "" || resource.ResourcePath.Contains("::");

    /// <summary>Копия файла данных; <c>null</c> — файл не загрузился. Повторный вызов отдаёт тот же объект.</summary>
    public Resource? Load(string path)
    {
        if (_byPath.TryGetValue(path, out Resource? cached))
            return cached;

        Resource? resource = ResourceLoader.Load(path, "", ResourceLoader.CacheMode.Ignore);
        if (resource == null)
            return null;

        // В словарь до обхода ссылок: файлы могут ссылаться друг на друга по кругу.
        _byPath[path] = resource;
        Relink(resource, path);
        return resource;
    }

    /// <summary>Копия по пути, если она уже загружена; иначе <c>null</c>.</summary>
    public Resource? Find(string path) => _byPath.GetValueOrDefault(path);

    /// <summary>
    /// Ставит в граф новый ресурс (копию, созданную админкой) под путём его будущего файла. Путь записывается
    /// в сам ресурс без кеша ресурсов (<see cref="Resource.SetPathCache"/>): игра этот объект не увидит.
    /// </summary>
    public void Adopt(Resource resource, string path)
    {
        resource.SetPathCache(path);
        _byPath[path] = resource;
    }

    /// <summary>Убирает ресурс из графа (копия не записалась).</summary>
    public void Forget(string path) => _byPath.Remove(path);

    // Обходит сохраняемые свойства и подменяет ссылки на файлы данных копиями. Подресурсы своего файла обходятся
    // вглубь: в них тоже бывают ссылки на файлы (бонус именного предмета → ресурс бонуса).
    private void Relink(Resource resource, string ownerPath)
    {
        foreach (Godot.Collections.Dictionary property in resource.GetPropertyList())
        {
            if (!AdminFields.IsDataProperty(property))
                continue;

            StringName name = property["name"].AsStringName();
            Variant value = resource.Get(name);
            if (value.VariantType == Variant.Type.Array)
            {
                // Массив ресурса — общий объект Godot: замена элемента меняет массив самого ресурса.
                Godot.Collections.Array array = value.AsGodotArray();
                for (int i = 0; i < array.Count; i++)
                {
                    if (array[i].AsGodotObject() is Resource item && Swap(item, ownerPath) is { } swapped)
                        array[i] = swapped;
                }
            }
            else if (value.VariantType == Variant.Type.Object && value.AsGodotObject() is Resource child
                     && Swap(child, ownerPath) is { } replaced)
            {
                resource.Set(name, replaced);
            }
        }
    }

    // Копия для ссылки на файл данных; null — ссылку менять не нужно (подресурс обойдён на месте или это не данные).
    private Resource? Swap(Resource reference, string ownerPath)
    {
        if (IsDataFile(reference.ResourcePath))
        {
            Resource? copy = Load(reference.ResourcePath);
            if (copy == null || ReferenceEquals(copy, reference))
                return null;
            // Номер ext_resource, под которым эта зависимость записана в файле-владельце.
            string id = reference.GetIdForPath(ownerPath);
            if (id != "")
                copy.SetIdForPath(ownerPath, id);
            return copy;
        }

        if (IsEmbedded(reference))
            Relink(reference, ownerPath);
        return null;
    }
}
