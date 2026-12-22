using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Проба сценария checks/camp/ui_gallery.gd: отдаёт предмет ячейки <see cref="ItemCell"/>, цену продажи и сравнение
/// предметов словарями Godot, которые GDScript умеет читать. Ни в одной сцене не стоит, сценарий создаёт её сам.
/// </summary>
public partial class GalleryProbe : Node
{
    public int ItemKey(ItemCell cell) => cell.Item is { } item ? RuntimeHelpers.GetHashCode(item) : 0;

    public Godot.Collections.Dictionary Describe(ItemCell cell)
    {
        var d = new Godot.Collections.Dictionary();
        if (cell.Item is not { } item)
            return d;
        d["rarity"] = (int)item.Rarity;
        d["rarity_key"] = UiColors.RarityKey(item.Rarity);
        d["level"] = item.Level;
        d["slot"] = (int)item.Slot;
        d["base"] = item.Base.Id;
        var props = new Godot.Collections.Array();
        foreach (ItemProperty p in item.Slot.MainProperties())
            props.Add(new Godot.Collections.Array { (int)p, item.ValueOf(p) });
        d["props"] = props;
        var affixes = new Godot.Collections.Array();
        foreach (AffixRoll a in item.Affixes)
            affixes.Add(new Godot.Collections.Array { a.AffixId, (int)a.Stat, (int)a.Kind, a.Value });
        d["affixes"] = affixes;
        return d;
    }

    public int SellPrice(ItemCell cell, int basePrice, float growth, float c, float u, float r, float e, float sell)
    {
        var rules = new PriceRules(basePrice, growth,
            new Dictionary<Rarity, float> { [Rarity.Common] = c, [Rarity.Uncommon] = u, [Rarity.Rare] = r, [Rarity.Epic] = e }, sell);
        return rules.SellPrice(cell.Item!);
    }

    public Godot.Collections.Dictionary Compare(ItemCell candidate, ItemCell equipped)
    {
        ItemComparison cmp = ItemComparison.Compare(candidate.Item!, equipped.Item);
        var props = new Godot.Collections.Array();
        foreach (PropertyDelta p in cmp.Properties)
            props.Add(new Godot.Collections.Array { (int)p.Property, p.Delta });
        var stats = new Godot.Collections.Array();
        foreach (StatDelta s in cmp.Stats)
            stats.Add(new Godot.Collections.Array { (int)s.Stat, (int)s.Kind, s.Delta });
        return new Godot.Collections.Dictionary { ["props"] = props, ["stats"] = stats, ["has_equipped"] = cmp.Equipped != null };
    }
}
