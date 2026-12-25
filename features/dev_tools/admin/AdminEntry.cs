using System.Collections.Generic;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>Вкладка админки. Числа — порядок вкладок в сцене.</summary>
public enum AdminTab
{
    Items = 0,
    Abilities = 1,
    Enemies = 2,
    Classes = 3,
}

/// <summary>
/// Один ресурс в списке админки: файл <c>.tres</c>, его копия в <see cref="AdminGraph"/>, вид для фильтра и отметка
/// «изменено». Часть модели админки (<see cref="AdminData"/>); виджеты получают из неё только строки для показа.
/// </summary>
public sealed class AdminEntry
{
    public AdminEntry(AdminTab tab, Resource resource, int kind, string kindText)
    {
        Tab = tab;
        Resource = resource;
        _kind = kind;
        KindText = kindText;
    }

    public AdminTab Tab { get; }

    /// <summary>Копия ресурса в графе админки: её правят строки карточки.</summary>
    public Resource Resource { get; }

    /// <summary>Путь файла: <c>res://data/…/&lt;Id&gt;.tres</c>.</summary>
    public string Path => Resource.ResourcePath;

    public string Id => Resource.Get("Id").AsString();

    /// <summary>Название для списка: <c>DisplayName</c>, если оно есть и не пусто, иначе Id.</summary>
    public string Title
    {
        get
        {
            Variant name = Resource.Get("DisplayName");
            return name.VariantType == Variant.Type.String && name.AsString() != "" ? name.AsString() : Id;
        }
    }

    /// <summary>Номер вида в фильтре вкладки (1 и дальше; 0 в фильтре — «все»).</summary>
    /// У класса вид зависит от правимого поля «Слот щита», поэтому считается при чтении, а не при создании строки.
    public int Kind => Resource is HeroClassDef heroClass ? (heroClass.HasShieldSlot ? 1 : 2) : _kind;

    private readonly int _kind;

    /// <summary>Вид для человека: «база: оружие», «применяемая», «босс».</summary>
    public string KindText { get; }

    /// <summary>Копия отличается от файла: правка ещё не записана.</summary>
    public bool Dirty { get; internal set; }

    /// <summary>Пометки о месте ресурса в игре: «не стоит ни в одной волне», «нигде не выпадает».</summary>
    public List<string> Notes { get; } = new();

    /// <summary>Ключ строки списка: путь файла уникален.</summary>
    public string Key => Path;
}
