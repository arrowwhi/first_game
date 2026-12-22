using System.Collections.Generic;
using Game.Shared;

namespace Game.Items;

/// <summary>
/// Названия баз и бонусов для виджетов из ресурсов предметов: <see cref="ItemBaseDef.DisplayName"/> и
/// <see cref="AffixDef.DisplayName"/> по Id. Реализует <see cref="IItemTextSource"/> из общего слоя: виджеты
/// в shared/ui ресурсов предметов не видят, а экран создаёт этот объект и передаёт его в подсказку через Setup.
/// Таблицы собираются один раз в конструкторе; ресурс только читается.
/// </summary>
// sealed class без базового класса движка: обычный объект C#, его не нужно добавлять в дерево сцены.
public sealed class ItemDatabaseTexts : IItemTextSource
{
    private readonly Dictionary<string, string> _baseNames = new();
    private readonly Dictionary<string, string> _affixNames = new();

    /// <param name="database">Все базы и наборы бонусов. Пустые элементы списков пропускаются.</param>
    public ItemDatabaseTexts(ItemDatabaseDef database)
    {
        foreach (ItemBaseDef? def in database.Bases)
        {
            if (def != null)
                _baseNames[def.Id] = def.DisplayName;
        }

        Godot.Collections.Array<AffixDef>[] pools =
        [
            database.MeleeWeaponAffixes, database.RangedWeaponAffixes, database.MagicWeaponAffixes,
            database.ShieldAffixes, database.HelmetAffixes, database.ChestAffixes,
            database.BootsAffixes, database.AmuletAffixes,
        ];
        foreach (Godot.Collections.Array<AffixDef> pool in pools)
        {
            foreach (AffixDef? def in pool)
            {
                if (def != null)
                    _affixNames[def.Id] = def.DisplayName;
            }
        }
    }

    public string? BaseName(string baseId) => _baseNames.GetValueOrDefault(baseId);

    public string? AffixName(string affixId) => _affixNames.GetValueOrDefault(affixId);
}
