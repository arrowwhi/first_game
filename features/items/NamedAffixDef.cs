using Game.Core.Items;
using Godot;

namespace Game.Items;

/// <summary>
/// Один бонус именного предмета: какой бонус (<see cref="AffixDef"/>) и его значение на уровне предмета 1.
/// Лежит подресурсом внутри .tres именного предмета (<see cref="NamedItemDef"/>), своего файла у него нет.
/// Из <see cref="AffixDef"/> берутся Id, характеристика и вид; диапазон Min/Max не нужен: значение задано вручную.
/// Бонус не обязан входить в набор слота базы (DESIGN.md, 6.3: «заранее заданные свойства»).
/// </summary>
[GlobalClass]
public partial class NamedAffixDef : Resource
{
    /// <summary>Какой бонус: Id, характеристика и вид.</summary>
    [Export] public AffixDef? Affix { get; set; }

    /// <summary>
    /// Значение на уровне предмета 1, как у <see cref="AffixDef.Min"/>: у процента и у характеристик-долей —
    /// доля (0,05 = +5 %). На уровне L растёт по формуле базы.
    /// </summary>
    [Export] public float Value { get; set; }

    /// <summary>Запись Core на уровне 1. Без <see cref="Affix"/> — <see cref="System.InvalidOperationException"/>.</summary>
    public AffixRoll ToRoll()
    {
        if (Affix == null)
            throw new System.InvalidOperationException("Бонус именного предмета без AffixDef.");
        return new AffixRoll(Affix.Id, Affix.Stat, Affix.Kind, Value);
    }
}
