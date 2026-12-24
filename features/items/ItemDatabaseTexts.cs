using System.Collections.Generic;
using Game.Core.Items;
using Game.Shared;
using Godot;

namespace Game.Items;

/// <summary>
/// Названия баз, бонусов и именных предметов для виджетов из ресурсов предметов: <see cref="ItemBaseDef.DisplayName"/>,
/// <see cref="AffixDef.DisplayName"/> и <see cref="NamedItemDef.DisplayName"/> по Id, названия классов героя —
/// <see cref="HeroClassDef.DisplayName"/> по номеру класса, значки предметов — <see cref="ItemDatabaseDef.IconFor"/>. Бонусы — из всех наборов и
/// у именных предметов (у них бывают бонусы вне наборов). Реализует <see cref="IItemTextSource"/> из общего слоя: виджеты
/// в shared/ui ресурсов предметов не видят, а экран создаёт этот объект и передаёт его в подсказку через Setup.
/// Таблицы названий собираются один раз в конструкторе, значки ищет сама база данных; ресурс только читается.
/// </summary>
// sealed class без базового класса движка: обычный объект C#, его не нужно добавлять в дерево сцены.
public sealed class ItemDatabaseTexts : IItemTextSource
{
    private readonly ItemDatabaseDef _database;
    private readonly Dictionary<string, string> _baseNames = new();
    private readonly Dictionary<string, string> _affixNames = new();
    private readonly Dictionary<string, string> _namedNames = new();
    private readonly Dictionary<HeroClass, string> _classNames = new();

    /// <param name="database">Все базы и наборы бонусов. Пустые элементы списков пропускаются.</param>
    /// <param name="classes">
    /// Классы героя (<c>ProfileRulesDef.Classes</c>); <c>null</c> — названий классов нет, подсказка покажет имя числа.
    /// </param>
    public ItemDatabaseTexts(ItemDatabaseDef database, IEnumerable<HeroClassDef>? classes = null)
    {
        _database = database;
        foreach (HeroClassDef? def in classes ?? [])
        {
            if (def != null)
                _classNames[def.Class] = def.Title;
        }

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

        foreach (AffixDef def in database.NamedAffixDefs())
            _affixNames[def.Id] = def.DisplayName;

        foreach (NamedItemDef? def in database.NamedItems)
        {
            if (def != null)
                _namedNames[def.Id] = def.DisplayName;
        }
    }

    public string? BaseName(string baseId) => _baseNames.GetValueOrDefault(baseId);

    public string? AffixName(string affixId) => _affixNames.GetValueOrDefault(affixId);

    public string? NamedName(string namedId) => _namedNames.GetValueOrDefault(namedId);

    public string? ClassName(HeroClass heroClass) => _classNames.GetValueOrDefault(heroClass);

    public Texture2D? Icon(ItemInstance item) => _database.IconFor(item);
}
