using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Save;
using Godot;

namespace Game.Items;

/// <summary>
/// Все данные предметов одним явным списком: базы и наборы бонусов по слотам (CLAUDE.md, «Данные», правило 5:
/// набор задаётся ресурсом-списком, а не сканированием папки). Экземпляр — data/items/item_database.tres.
/// <para>
/// У оружия свой набор на каждый тип: бонус «урон» — это усиление своего типа (MeleePower, RangedPower, MagicPower).
/// Один <see cref="AffixDef"/> может стоять в нескольких наборах.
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
    /// Справочник для загрузки сохранения: все базы и все бонусы из всех наборов, каждый один раз.
    /// Один и тот же ресурс бонуса в нескольких наборах попадает в справочник один раз; два разных ресурса
    /// с одним Id — ошибка (<see cref="ArgumentException"/> из <see cref="ItemCatalog"/>).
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

        return new ItemCatalog(BaseSpecs(), affixes);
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

    private Dictionary<(ItemSlot, WeaponType?), AffixSpec[]> BuildPools()
    {
        // Одна запись на один ресурс AffixDef, даже если он стоит в нескольких наборах.
        var specs = new Dictionary<AffixDef, AffixSpec>(ReferenceEqualityComparer.Instance);

        AffixSpec[] Pool(Godot.Collections.Array<AffixDef> defs, string name)
        {
            var pool = new AffixSpec[defs.Count];
            for (int i = 0; i < defs.Count; i++)
            {
                AffixDef? def = defs[i];
                if (def == null)
                    throw new InvalidOperationException($"{ResourcePath}: пустой элемент {i} в {name}.");
                if (!specs.TryGetValue(def, out AffixSpec? spec))
                {
                    spec = def.ToSpec();
                    specs[def] = spec;
                }
                pool[i] = spec;
            }

            return pool;
        }

        // Локальная функция Pool выше видит specs и this, как лямбда C++ с захватом [&].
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
