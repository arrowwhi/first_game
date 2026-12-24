using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Save;
using Game.Weapons;
using Godot;

namespace Game.Items;

/// <summary>
/// Все данные предметов одним явным списком: базы и наборы бонусов по слотам (CLAUDE.md, «Данные», правило 5:
/// набор задаётся ресурсом-списком, а не сканированием папки). Экземпляр — data/items/item_database.tres.
/// <para>
/// У оружия свой набор на каждый тип: бонус «урон» — это усиление своего типа (MeleePower, RangedPower, MagicPower).
/// Один <see cref="AffixDef"/> может стоять в нескольких наборах.
/// </para>
/// <para>
/// Шаг 11: явный список именных предметов <see cref="NamedItems"/>. Их бонусы могут быть вне наборов слотов:
/// справочник сохранений (<see cref="BuildCatalog"/>) и названия для интерфейса включают и их.
/// </para>
/// Записи Core строятся при первом обращении и дальше берутся из кеша: во время игры ресурс только читается.
/// </summary>
[GlobalClass]
public partial class ItemDatabaseDef : Resource
{
    // Кеш записей. Поля без [Export] в .tres не попадают: это обычное состояние объекта C#.
    private ItemBaseSpec[]? _baseSpecs;
    private Dictionary<string, ItemBaseDef>? _baseDefsById;
    private Dictionary<(ItemSlot, WeaponType?), AffixSpec[]>? _pools;
    private NamedItemSpec[]? _namedSpecs;
    private Dictionary<string, NamedItemDef>? _namedDefsById;
    // Одна запись AffixSpec на один ресурс AffixDef: и в наборах, и у именных. Ключ сравнивается по ссылке.
    private readonly Dictionary<AffixDef, AffixSpec> _affixSpecs = new(ReferenceEqualityComparer.Instance);

    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Все базы предметов. Id не повторяются.</summary>
    [Export] public Godot.Collections.Array<ItemBaseDef> Bases { get; set; } = new();

    [ExportGroup("Бонусы оружия")]
    [Export] public Godot.Collections.Array<AffixDef> MeleeWeaponAffixes { get; set; } = new();
    [Export] public Godot.Collections.Array<AffixDef> RangedWeaponAffixes { get; set; } = new();
    [Export] public Godot.Collections.Array<AffixDef> MagicWeaponAffixes { get; set; } = new();

    [ExportGroup("Бонусы остальных слотов")]
    [Export] public Godot.Collections.Array<AffixDef> ShieldAffixes { get; set; } = new();
    [Export] public Godot.Collections.Array<AffixDef> HelmetAffixes { get; set; } = new();
    [Export] public Godot.Collections.Array<AffixDef> ChestAffixes { get; set; } = new();
    [Export] public Godot.Collections.Array<AffixDef> BootsAffixes { get; set; } = new();
    [Export] public Godot.Collections.Array<AffixDef> AmuletAffixes { get; set; } = new();

    /// <summary>Именные предметы (DESIGN.md, 6.3), явным списком. Id не повторяются.</summary>
    [ExportGroup("Именные предметы")]
    [Export] public Godot.Collections.Array<NamedItemDef> NamedItems { get; set; } = new();

    /// <summary>Записи всех баз в порядке <see cref="Bases"/>.</summary>
    /// <exception cref="InvalidOperationException">В <see cref="Bases"/> пустой элемент.</exception>
    /// <exception cref="ArgumentException">Неверные поля базы (из конструктора <see cref="ItemBaseSpec"/>).</exception>
    public IReadOnlyList<ItemBaseSpec> BaseSpecs()
    {
        // ??= — присвоить, только если ещё null: ленивое создание кеша, как if (!p) p = make(); в C++.
        _baseSpecs ??= BuildBaseSpecs();
        return _baseSpecs;
    }

    /// <summary>
    /// Набор бонусов для слота базы: у оружия — набор его типа. Возвращается тот же список при каждом вызове.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Слот или тип оружия вне перечисления.</exception>
    /// <exception cref="InvalidOperationException">В наборе пустой элемент.</exception>
    public IReadOnlyList<AffixSpec> AffixesFor(ItemBaseSpec itemBase)
    {
        ArgumentNullException.ThrowIfNull(itemBase);
        _pools ??= BuildPools();
        // У не-оружия WeaponType равен null, поэтому ключ (слот, тип оружия) подходит для всех слотов.
        return _pools.TryGetValue((itemBase.Slot, itemBase.WeaponType), out AffixSpec[]? pool)
            ? pool
            : throw new ArgumentOutOfRangeException(nameof(itemBase), $"Нет набора бонусов для {itemBase.Slot} {itemBase.WeaponType}.");
    }

    /// <summary>
    /// Справочник для загрузки сохранения: все базы, все бонусы из всех наборов и бонусы именных предметов, каждый
    /// один раз, и все именные предметы. Один и тот же ресурс бонуса в нескольких наборах (или в наборе и у именного)
    /// попадает в справочник один раз; два разных ресурса с одним Id — ошибка (<see cref="ArgumentException"/>
    /// из <see cref="ItemCatalog"/>).
    /// </summary>
    public ItemCatalog BuildCatalog()
    {
        _pools ??= BuildPools();
        // Сравнение по ссылке, как std::set<const AffixSpec*>: одна запись на один ресурс.
        var seen = new HashSet<AffixSpec>(ReferenceEqualityComparer.Instance);
        var affixes = new List<AffixSpec>();
        foreach (AffixSpec[] pool in _pools.Values)
        {
            foreach (AffixSpec affix in pool)
            {
                if (seen.Add(affix))
                    affixes.Add(affix);
            }
        }

        foreach (AffixDef def in NamedAffixDefs())
        {
            AffixSpec affix = AffixSpecOf(def);
            if (seen.Add(affix))
                affixes.Add(affix);
        }

        return new ItemCatalog(BaseSpecs(), affixes, NamedSpecs());
    }

    /// <summary>
    /// Записи всех именных предметов в порядке <see cref="NamedItems"/>. База каждого — тот же объект
    /// <see cref="ItemBaseSpec"/>, что в <see cref="BaseSpecs"/>. Возвращается тот же список при каждом вызове.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Пустой элемент, именной без базы, база не из <see cref="Bases"/> или пустой бонус.
    /// </exception>
    /// <exception cref="ArgumentException">Неверные поля (из конструкторов Core).</exception>
    public IReadOnlyList<NamedItemSpec> NamedSpecs()
    {
        _namedSpecs ??= BuildNamedSpecs();
        return _namedSpecs;
    }

    /// <summary>Ресурс именного предмета по Id (обычно <c>item.NamedId</c>): отсюда его название.</summary>
    /// <returns><c>false</c>, если именного с таким Id в <see cref="NamedItems"/> нет.</returns>
    /// <exception cref="InvalidOperationException">В <see cref="NamedItems"/> пустой элемент или Id повторяется.</exception>
    public bool TryGetNamedDef(string id, [MaybeNullWhen(false)] out NamedItemDef def)
    {
        ArgumentNullException.ThrowIfNull(id);
        _namedDefsById ??= BuildNamedDefsById();
        return _namedDefsById.TryGetValue(id, out def);
    }

    /// <summary>
    /// Ресурсы бонусов всех именных предметов, каждый один раз (сравнение по ссылке). Пустые элементы пропускаются:
    /// о них сообщают <see cref="NamedSpecs"/> и проверочная сцена.
    /// </summary>
    public IReadOnlyList<AffixDef> NamedAffixDefs()
    {
        var seen = new HashSet<AffixDef>(ReferenceEqualityComparer.Instance);
        var result = new List<AffixDef>();
        foreach (NamedItemDef? named in NamedItems)
        {
            if (named == null)
                continue;
            foreach (NamedAffixDef? entry in named.Affixes)
            {
                if (entry?.Affix is { } affix && seen.Add(affix))
                    result.Add(affix);
            }
        }

        return result;
    }

    /// <summary>
    /// Ресурс базы по Id (обычно <c>item.Base.Id</c>): путь от предмета Core к его WeaponDef или ShieldDef.
    /// По одной записи <see cref="ItemBaseSpec"/> базы с одинаковым типом оружия (staff и meteor_staff) не различить.
    /// </summary>
    /// <returns><c>false</c>, если базы с таким Id в <see cref="Bases"/> нет.</returns>
    /// <exception cref="InvalidOperationException">В <see cref="Bases"/> пустой элемент или Id повторяется.</exception>
    // [MaybeNullWhen(false)] — подсказка компилятору: при false def может быть null, как у Dictionary.TryGetValue.
    public bool TryGetBaseDef(string id, [MaybeNullWhen(false)] out ItemBaseDef def)
    {
        ArgumentNullException.ThrowIfNull(id);
        _baseDefsById ??= BuildBaseDefsById();
        return _baseDefsById.TryGetValue(id, out def);
    }

    /// <summary>
    /// Значок предмета для интерфейса: у именного — его <see cref="NamedItemDef.Icon"/>, а если он не задан или
    /// именного нет в <see cref="NamedItems"/>, — <see cref="ItemBaseDef.Icon"/> базы по <c>item.Base.Id</c>.
    /// </summary>
    /// <returns><c>null</c>, если значка нет ни у именного, ни у базы или базы нет в <see cref="Bases"/>.</returns>
    /// <exception cref="InvalidOperationException">В <see cref="Bases"/> или <see cref="NamedItems"/> пустой элемент или Id повторяется.</exception>
    public Texture2D? IconFor(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.NamedId is { } namedId && TryGetNamedDef(namedId, out NamedItemDef? named) && named.Icon != null)
            return named.Icon;
        return TryGetBaseDef(item.Base.Id, out ItemBaseDef? itemBase) ? itemBase.Icon : null;
    }

    /// <summary>
    /// Значок оружия по его ресурсу: <see cref="ItemBaseDef.Icon"/> первой базы из <see cref="Bases"/>, у которой
    /// <see cref="ItemBaseDef.Weapon"/> с тем же Id. Для строки слотов HUD: герой знает только <see cref="WeaponDef"/>
    /// своих слотов, а не предмет, поэтому у именного оружия здесь значок его базы.
    /// </summary>
    /// <returns><c>null</c>, если ни одна база не ссылается на это оружие или у неё нет значка.</returns>
    public Texture2D? IconForWeapon(WeaponDef weapon)
    {
        ArgumentNullException.ThrowIfNull(weapon);
        foreach (ItemBaseDef? def in Bases)
        {
            if (def?.Weapon != null && (def.Weapon == weapon || def.Weapon.Id == weapon.Id))
                return def.Icon;
        }

        return null;
    }

    /// <summary>Наборы по слотам с подписью для журнала: так проверочная сцена обходит все наборы, даже без баз.</summary>
    public IEnumerable<(string Name, IReadOnlyList<AffixSpec> Pool)> AllPools()
    {
        _pools ??= BuildPools();
        foreach (((ItemSlot slot, WeaponType? type), AffixSpec[] pool) in _pools)
            yield return (type is null ? slot.ToString() : $"{slot}/{type}", pool);
    }

    private ItemBaseSpec[] BuildBaseSpecs()
    {
        var specs = new ItemBaseSpec[Bases.Count];
        for (int i = 0; i < Bases.Count; i++)
        {
            ItemBaseDef? def = Bases[i];
            if (def == null)
                throw new InvalidOperationException($"{ResourcePath}: пустой элемент {i} в Bases.");
            specs[i] = def.ToSpec();
        }

        return specs;
    }

    private Dictionary<string, ItemBaseDef> BuildBaseDefsById()
    {
        var byId = new Dictionary<string, ItemBaseDef>();
        for (int i = 0; i < Bases.Count; i++)
        {
            ItemBaseDef? def = Bases[i];
            if (def == null)
                throw new InvalidOperationException($"{ResourcePath}: пустой элемент {i} в Bases.");
            if (!byId.TryAdd(def.Id, def))
                throw new InvalidOperationException($"{ResourcePath}: Id базы «{def.Id}» повторяется в Bases.");
        }

        return byId;
    }

    private NamedItemSpec[] BuildNamedSpecs()
    {
        IReadOnlyList<ItemBaseSpec> bases = BaseSpecs();
        var specs = new NamedItemSpec[NamedItems.Count];
        for (int i = 0; i < NamedItems.Count; i++)
        {
            NamedItemDef? def = NamedItems[i];
            if (def == null)
                throw new InvalidOperationException($"{ResourcePath}: пустой элемент {i} в NamedItems.");
            if (def.Base == null)
                throw new InvalidOperationException($"{ResourcePath}: у именного {def.Id} не задана база.");

            // База ищется по ссылке на ресурс: именной ссылается на тот же .tres, что стоит в Bases.
            int baseIndex = Bases.IndexOf(def.Base);
            if (baseIndex < 0)
                throw new InvalidOperationException($"{ResourcePath}: база {def.Base.Id} именного {def.Id} не стоит в Bases.");
            specs[i] = def.ToSpec(bases[baseIndex]);
        }

        return specs;
    }

    private Dictionary<string, NamedItemDef> BuildNamedDefsById()
    {
        var byId = new Dictionary<string, NamedItemDef>();
        for (int i = 0; i < NamedItems.Count; i++)
        {
            NamedItemDef? def = NamedItems[i];
            if (def == null)
                throw new InvalidOperationException($"{ResourcePath}: пустой элемент {i} в NamedItems.");
            if (!byId.TryAdd(def.Id, def))
                throw new InvalidOperationException($"{ResourcePath}: Id именного «{def.Id}» повторяется в NamedItems.");
        }

        return byId;
    }

    // Одна запись на один ресурс AffixDef, где бы он ни стоял: в наборе или у именного.
    private AffixSpec AffixSpecOf(AffixDef def)
    {
        if (!_affixSpecs.TryGetValue(def, out AffixSpec? spec))
        {
            spec = def.ToSpec();
            _affixSpecs[def] = spec;
        }

        return spec;
    }

    private Dictionary<(ItemSlot, WeaponType?), AffixSpec[]> BuildPools()
    {
        AffixSpec[] Pool(Godot.Collections.Array<AffixDef> defs, string name)
        {
            var pool = new AffixSpec[defs.Count];
            for (int i = 0; i < defs.Count; i++)
            {
                AffixDef? def = defs[i];
                if (def == null)
                    throw new InvalidOperationException($"{ResourcePath}: пустой элемент {i} в {name}.");
                pool[i] = AffixSpecOf(def);
            }

            return pool;
        }

        // Локальная функция Pool выше видит this, как лямбда C++ с захватом [&].
        return new Dictionary<(ItemSlot, WeaponType?), AffixSpec[]>
        {
            [(ItemSlot.Weapon, WeaponType.Melee)] = Pool(MeleeWeaponAffixes, nameof(MeleeWeaponAffixes)),
            [(ItemSlot.Weapon, WeaponType.Ranged)] = Pool(RangedWeaponAffixes, nameof(RangedWeaponAffixes)),
            [(ItemSlot.Weapon, WeaponType.Magic)] = Pool(MagicWeaponAffixes, nameof(MagicWeaponAffixes)),
            [(ItemSlot.Shield, null)] = Pool(ShieldAffixes, nameof(ShieldAffixes)),
            [(ItemSlot.Helmet, null)] = Pool(HelmetAffixes, nameof(HelmetAffixes)),
            [(ItemSlot.Chest, null)] = Pool(ChestAffixes, nameof(ChestAffixes)),
            [(ItemSlot.Boots, null)] = Pool(BootsAffixes, nameof(BootsAffixes)),
            [(ItemSlot.Amulet, null)] = Pool(AmuletAffixes, nameof(AmuletAffixes)),
        };
    }
}
