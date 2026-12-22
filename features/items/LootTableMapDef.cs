using System;
using System.Collections.Generic;
using Game.Core.Items;
using Godot;

namespace Game.Items;

/// <summary>
/// Какая таблица добычи у какого врага. Экземпляр — data/loot/loot_map.tres.
/// <para>
/// ЧЕРНОВИК. Поля с таблицей в <c>EnemyDef</c> нет: фича врагов не видит фичу предметов (CLAUDE.md, правило 3
/// зависимостей: items правее enemies). Поэтому связь лежит здесь, на стороне предметов, и идёт по строковому
/// <c>EnemyDef.Id</c>: заход сообщает о смерти врага его Id, а <see cref="LootController"/> ищет таблицу по карте.
/// </para>
/// Записи Core строятся при первом обращении и дальше берутся из кеша: во время игры ресурс только читается.
/// </summary>
[GlobalClass]
public partial class LootTableMapDef : Resource
{
    // Кеш: таблица по Id врага и таблица по умолчанию. Поля без [Export] в .tres не попадают.
    private Dictionary<string, LootTableSpec>? _byEnemy;
    private LootTableSpec? _default;

    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Строки карты. Id врага не повторяются и не пусты, таблица задана.</summary>
    [Export] public Godot.Collections.Array<LootTableEntryDef> Entries { get; set; } = new();

    /// <summary>Таблица для врага, которого нет в <see cref="Entries"/> (и для пустого Id). Обязательна.</summary>
    [Export] public LootTableDef? DefaultTable { get; set; }

    /// <summary>
    /// Таблица врага с этим Id; врага нет в карте или Id пуст — <see cref="DefaultTable"/>.
    /// Для одного ресурса таблицы возвращается одна и та же запись.
    /// </summary>
    /// <exception cref="InvalidOperationException">Карта неверна: см. <see cref="Validate"/>.</exception>
    /// <exception cref="ArgumentException">Неверные числа таблицы (из конструктора <see cref="LootTableSpec"/>).</exception>
    public LootTableSpec TableFor(string enemyId)
    {
        if (_byEnemy == null)
            Build();
        // ! — «здесь не null»: Build заполнил оба поля или бросил исключение (в C++ это был бы просто указатель).
        return enemyId != null && _byEnemy!.TryGetValue(enemyId, out LootTableSpec? spec) ? spec : _default!;
    }

    /// <summary>
    /// Ресурс таблицы врага с этим Id (для чисел вне <see cref="LootTableSpec"/>, например опыта);
    /// врага нет в карте или Id пуст — <see cref="DefaultTable"/>. Карта неверна — исключение, как у <see cref="TableFor"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Карта неверна: см. <see cref="Validate"/>.</exception>
    public LootTableDef TableDefFor(string enemyId)
    {
        if (Validate() is { Count: > 0 } errors)
            throw new InvalidOperationException($"{ResourcePath}: {string.Join("; ", errors)}.");

        foreach (LootTableEntryDef entry in Entries)
        {
            if (entry.EnemyId == enemyId)
                return entry.Table!;
        }

        return DefaultTable!;
    }

    /// <summary>
    /// Есть ли у врага с этим Id своя строка в карте. Нет — <see cref="TableFor"/> даст таблицу по умолчанию:
    /// так новый враг (стрелок, босс) работает и до записи в карту, а вызывающий может о нём предупредить.
    /// </summary>
    public bool HasEntry(string enemyId)
    {
        if (_byEnemy == null)
            Build();
        return enemyId != null && _byEnemy!.ContainsKey(enemyId);
    }

    /// <summary>
    /// Ошибки карты: пустая строка, пустой Id врага, строка без таблицы, повтор Id врага, нет таблицы по умолчанию.
    /// Пусто — карта верна. Числа самих таблиц здесь не проверяются.
    /// </summary>
    public List<string> Validate()
    {
        var errors = new List<string>();
        if (DefaultTable == null)
            errors.Add("не задана таблица по умолчанию (DefaultTable)");

        var seen = new HashSet<string>();
        for (int i = 0; i < Entries.Count; i++)
        {
            LootTableEntryDef? entry = Entries[i];
            if (entry == null)
            {
                errors.Add($"строка {i} пуста");
                continue;
            }

            if (string.IsNullOrWhiteSpace(entry.EnemyId))
                errors.Add($"строка {i}: пустой Id врага");
            else if (!seen.Add(entry.EnemyId))
                errors.Add($"строка {i}: Id врага «{entry.EnemyId}» повторяется");
            if (entry.Table == null)
                errors.Add($"строка {i} ({entry.EnemyId}): не задана таблица");
        }

        return errors;
    }

    private void Build()
    {
        List<string> errors = Validate();
        if (errors.Count > 0)
            throw new InvalidOperationException($"{ResourcePath}: {string.Join("; ", errors)}.");

        // Одна запись на один ресурс таблицы: сравнение по ссылке, как std::map<const LootTableDef*, ...>.
        var specs = new Dictionary<LootTableDef, LootTableSpec>(ReferenceEqualityComparer.Instance);
        LootTableSpec SpecOf(LootTableDef def)
        {
            if (!specs.TryGetValue(def, out LootTableSpec? spec))
            {
                spec = def.ToSpec();
                specs[def] = spec;
            }
            return spec;
        }

        var byEnemy = new Dictionary<string, LootTableSpec>();
        foreach (LootTableEntryDef entry in Entries)
            byEnemy[entry.EnemyId] = SpecOf(entry.Table!);

        _default = SpecOf(DefaultTable!);
        _byEnemy = byEnemy;
    }
}
