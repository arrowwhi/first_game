using System.Collections.Generic;
using Game.Core.Talents;
using Godot;

namespace Game.Shared;

/// <summary>
/// Узел дерева талантов (DESIGN.md, 6.7): имя и описание для интерфейса, ярус, ранги, цена и числа. Лежит подресурсом
/// внутри своей ветки (<see cref="TalentBranchDef"/>), своего файла не имеет. В Core уходит через <see cref="ToSpec"/>
/// как <see cref="TalentNodeSpec"/>. Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class TalentNodeDef : Resource
{
    /// <summary>
    /// Id узла, единственный в дереве класса. По нему раскладку хранит сохранение: после выпуска не меняется,
    /// хотя файла с таким именем нет.
    /// </summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Название для интерфейса («Жажда крови»). Пустое — интерфейс покажет Id.</summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>
    /// Описание с подстановкой чисел из <see cref="Values"/>: <c>{heal}</c> — как есть, <c>{heal%}</c> — доля в процентах.
    /// Готовый текст — <see cref="DescriptionText"/>.
    /// </summary>
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";

    /// <summary>Ярус: 1 — корень, 2 — средний, 3 — ключевой.</summary>
    [Export] public int Tier { get; set; } = 1;

    /// <summary>Число рангов, 1–3.</summary>
    [Export] public int Ranks { get; set; } = 1;

    /// <summary>Цена одного ранга в очках, 1–3.</summary>
    [Export] public int RankCost { get; set; } = 1;

    /// <summary>
    /// Числа узла по имени: по значению на ранг или одно на все ранги. Доли хранятся долями (6 % — 0,06).
    /// </summary>
    [Export] public Godot.Collections.Dictionary<string, float[]> Values { get; set; } = new();

    /// <summary>
    /// Что узел делает в бою. Числа эффект берёт из <see cref="Values"/> этого же узла: те же, что в описании.
    /// Пусто — узел ещё ничего не делает, интерфейс об этом предупреждает
    /// (<see cref="TalentTreeDef.HasNodesWithoutEffect"/>).
    /// </summary>
    [Export] public TalentEffectDef? Effect { get; set; }

    /// <summary>Имя для интерфейса: <see cref="DisplayName"/>, а если оно пустое — <see cref="Id"/>.</summary>
    public string Title => string.IsNullOrWhiteSpace(DisplayName) ? Id : DisplayName;

    /// <summary>
    /// Описание с числами: ранг 0 — всех рангов через « / », иначе одного (<see cref="TalentText.Format"/>).
    /// </summary>
    public string DescriptionText(int rank) => TalentText.Format(Description, ToSpec(), rank);

    /// <summary>Запись для Core. Неверные данные — исключение конструктора <see cref="TalentNodeSpec"/>.</summary>
    public TalentNodeSpec ToSpec()
    {
        var values = new Dictionary<string, float[]>();
        foreach ((string name, float[] byRank) in Values)
            values.Add(name, byRank);
        return new TalentNodeSpec(Id, Tier, Ranks, RankCost, values);
    }
}
