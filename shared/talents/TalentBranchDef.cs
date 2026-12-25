using System;
using System.Collections.Generic;
using Game.Core.Talents;
using Godot;

namespace Game.Shared;

/// <summary>
/// Ветка дерева талантов (DESIGN.md, 6.7): четыре узла подресурсами. Экземпляры — data/talents/&lt;класс&gt;_&lt;ветка&gt;.tres.
/// В Core уходит через <see cref="ToSpec"/> как <see cref="TalentBranchSpec"/>.
/// </summary>
[GlobalClass]
public partial class TalentBranchDef : Resource
{
    /// <summary>Имя файла .tres без расширения. Выбранную стихию по нему хранит сохранение: Id не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Название для интерфейса («Кровь»). Пустое — интерфейс покажет Id.</summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>
    /// Группа выбора: из веток с одной группой активна одна выбранная (стихии мага — <c>element</c>).
    /// Пусто — ветка доступна всегда.
    /// </summary>
    [Export] public string ChoiceGroup { get; set; } = "";

    /// <summary>Корень, ярус 1.</summary>
    [Export] public TalentNodeDef? Root { get; set; }

    /// <summary>Первый узел второго яруса.</summary>
    [Export] public TalentNodeDef? MiddleA { get; set; }

    /// <summary>Второй узел второго яруса.</summary>
    [Export] public TalentNodeDef? MiddleB { get; set; }

    /// <summary>Ключевой узел, ярус 3.</summary>
    [Export] public TalentNodeDef? Keystone { get; set; }

    /// <summary>Имя для интерфейса: <see cref="DisplayName"/>, а если оно пустое — <see cref="Id"/>.</summary>
    public string Title => string.IsNullOrWhiteSpace(DisplayName) ? Id : DisplayName;

    /// <summary>Заданные узлы ветки в порядке ярусов.</summary>
    // yield return — ленивая последовательность: узлы выдаются по одному при обходе, как генератор.
    public IEnumerable<TalentNodeDef> Nodes
    {
        get
        {
            foreach (TalentNodeDef? node in new[] { Root, MiddleA, MiddleB, Keystone })
            {
                if (node != null)
                    yield return node;
            }
        }
    }

    /// <summary>Запись для Core.</summary>
    /// <exception cref="InvalidOperationException">Не задан один из узлов.</exception>
    /// <exception cref="ArgumentException">Неверные данные (из конструкторов Core).</exception>
    public TalentBranchSpec ToSpec() => new(Id, Node(Root, nameof(Root)), Node(MiddleA, nameof(MiddleA)),
        Node(MiddleB, nameof(MiddleB)), Node(Keystone, nameof(Keystone)),
        string.IsNullOrWhiteSpace(ChoiceGroup) ? null : ChoiceGroup);

    private TalentNodeSpec Node(TalentNodeDef? node, string place) =>
        node?.ToSpec() ?? throw new InvalidOperationException($"{ResourcePath}: не задан узел {place}.");
}
