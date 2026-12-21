using System.Diagnostics.CodeAnalysis;
using Game.Core.Items;

namespace Game.Core.Save;

/// <summary>Простой справочник <see cref="IItemCatalog"/> на словарях: списки баз и бонусов приходят готовыми.</summary>
public sealed class ItemCatalog : IItemCatalog
{
    private readonly Dictionary<string, ItemBaseSpec> _bases = new();
    private readonly Dictionary<string, AffixSpec> _affixes = new();

    /// <exception cref="ArgumentNullException">Список или его элемент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Id базы или бонуса встречается дважды.</exception>
    public ItemCatalog(IEnumerable<ItemBaseSpec> bases, IEnumerable<AffixSpec> affixes)
    {
        ArgumentNullException.ThrowIfNull(bases);
        ArgumentNullException.ThrowIfNull(affixes);

        foreach (ItemBaseSpec itemBase in bases)
        {
            if (itemBase is null)
                throw new ArgumentNullException(nameof(bases), "В списке баз есть пустой элемент.");
            // TryAdd возвращает false, если ключ уже есть, как insert(...).second в std::map.
            if (!_bases.TryAdd(itemBase.Id, itemBase))
                throw new ArgumentException($"База {itemBase.Id} встречается дважды.", nameof(bases));
        }

        foreach (AffixSpec affix in affixes)
        {
            if (affix is null)
                throw new ArgumentNullException(nameof(affixes), "В списке бонусов есть пустой элемент.");
            if (!_affixes.TryAdd(affix.Id, affix))
                throw new ArgumentException($"Бонус {affix.Id} встречается дважды.", nameof(affixes));
        }
    }

    public bool TryGetBase(string id, [MaybeNullWhen(false)] out ItemBaseSpec itemBase)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _bases.TryGetValue(id, out itemBase);
    }

    public bool TryGetAffix(string id, [MaybeNullWhen(false)] out AffixSpec affix)
    {
        ArgumentNullException.ThrowIfNull(id);
        return _affixes.TryGetValue(id, out affix);
    }
}
