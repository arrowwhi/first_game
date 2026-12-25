using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Abilities;
using Game.Enemies;
using Game.Items;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Проверка данных админки перед записью — теми же правилами, что уже есть в игре и в проверках:
/// <list type="bullet">
/// <item><c>ToSpec()</c> каждого изменённого ресурса и его подресурсов: неверные значения дают исключения
/// конструкторов записей Core (бонус с минимумом больше максимума, база оружия без оружия);</item>
/// <item><see cref="AbilityDef.DataError"/> — ошибки данных способности, которых не ловит запись Core;</item>
/// <item>набор способностей <see cref="AbilityPoolDef.ToPool"/> — как его собирает заход (повтор Id, усиление без
/// своей применяемой);</item>
/// <item>проверочная сцена предметов <see cref="ItemDataCheck"/> целиком (<see cref="ItemDataCheck.RunChecks"/>):
/// Id и имена файлов, генератор, круг сохранения, таблицы и карта добычи, именные, ступени, классы;</item>
/// <item>классы героя <see cref="AdminClassRules"/>: Id, стартовые предметы своего класса, приём и модель;</item>
/// <item>карта добычи <see cref="LootTableMapDef.Validate"/>;</item>
/// <item>числа врага <see cref="AdminEnemyRules"/>: у <see cref="EnemyDef"/> нет <c>ToSpec()</c>, правила
/// написаны в админке;</item>
/// <item>числа с плавающей точкой — конечные.</item>
/// </list>
/// Проверяется граф админки целиком, с её несохранёнными правками: запись идёт сразу для всех изменённых ресурсов,
/// поэтому это и есть данные после записи.
/// </summary>
public sealed class AdminValidator
{
    private const string ItemDataCheckScene = "res://features/items/item_data_check.tscn";

    private readonly PackedScene? _itemCheckScene = GD.Load<PackedScene>(ItemDataCheckScene);

    /// <summary>Ошибки данных; пусто — можно писать.</summary>
    /// <param name="data">Модель админки: граф и списки.</param>
    /// <param name="changed">Ресурсы, которые будут записаны.</param>
    /// <param name="itemsChanged">Затронуты предметы, карта добычи или классы героя: они ссылаются друг на друга
    /// по Id, поэтому проверяются вместе — правила классов и проверочная сцена предметов.</param>
    /// <param name="abilitiesChanged">Затронут набор способностей.</param>
    public List<string> Validate(AdminData data, IEnumerable<Resource> changed, bool itemsChanged, bool abilitiesChanged)
    {
        var errors = new List<string>();
        foreach (Resource resource in changed)
            CheckResource(resource, AdminFields.NameOf(resource), errors, new HashSet<Resource>(ReferenceEqualityComparer.Instance));

        if (abilitiesChanged)
            CheckPool(data.FreshPool(), errors);
        if (itemsChanged)
        {
            int before = errors.Count;
            AdminClassRules.Check(data.ProfileRules, data.Database.Bases, errors);
            // Ошибки классов проверочная сцена повторила бы своими словами: хватит первых.
            if (errors.Count == before)
                CheckItems(data, errors);
        }

        return errors;
    }

    // ToSpec(), DataError и конечные числа одного ресурса и его подресурсов (своих, без файла).
    private static void CheckResource(Resource resource, string label, List<string> errors, HashSet<Resource> seen)
    {
        if (!seen.Add(resource))
            return;

        // Метод ToSpec() без параметров есть у большинства *Def (CLAUDE.md, «Слои и сборки», 4). Ищем его
        // отражением (reflection — сведения о типе во время работы, в C++ такого нет без RTTI-надстроек),
        // чтобы новый *Def проверялся без правки админки.
        MethodInfo? toSpec = resource.GetType().GetMethod("ToSpec", BindingFlags.Public | BindingFlags.Instance,
            binder: null, Type.EmptyTypes, modifiers: null);
        if (toSpec != null)
        {
            try
            {
                toSpec.Invoke(resource, null);
            }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                errors.Add($"{label}: {e.InnerException.Message}");
            }
        }

        if (resource is AbilityDef ability && ability.DataError is { } dataError)
            errors.Add($"{label}: {dataError}");
        if (resource is EnemyDef enemy)
            errors.AddRange(AdminEnemyRules.Check(enemy, label));

        foreach (Godot.Collections.Dictionary property in resource.GetPropertyList())
        {
            if (!AdminFields.IsDataProperty(property))
                continue;
            string name = property["name"].AsString();
            Variant value = resource.Get(name);
            if (value.VariantType == Variant.Type.Float && !double.IsFinite(value.AsDouble()))
                errors.Add($"{label}: {AdminLabels.Property(name)} — не число.");
            else if (value.VariantType == Variant.Type.Object && value.AsGodotObject() is Resource sub && AdminGraph.IsEmbedded(sub))
                CheckResource(sub, $"{label} / {AdminLabels.Property(name)}", errors, seen);
            else if (value.VariantType == Variant.Type.Array)
            {
                Godot.Collections.Array array = value.AsGodotArray();
                for (int i = 0; i < array.Count; i++)
                {
                    if (array[i].AsGodotObject() is Resource item && AdminGraph.IsEmbedded(item))
                        CheckResource(item, $"{label} / {AdminLabels.Property(name)} {i + 1}", errors, seen);
                    else if (array[i].VariantType == Variant.Type.Float && !double.IsFinite(array[i].AsDouble()))
                        errors.Add($"{label}: {AdminLabels.Property(name)} {i + 1} — не число.");
                }
            }
        }
    }

    // Набор способностей так, как его собирает RunAbilitiesController: записи Core и DataError каждой.
    private static void CheckPool(AbilityPoolDef pool, List<string> errors)
    {
        try
        {
            pool.ToPool();
        }
        catch (ArgumentException e)
        {
            errors.Add($"набор способностей {pool.Id}: {e.Message}");
        }

        foreach (AbilityDef? def in pool.Abilities.Where(d => d != null))
        {
            if (def!.DataError is { } error)
                errors.Add($"{def.Id}: {error}");
        }
    }

    private void CheckItems(AdminData data, List<string> errors)
    {
        if (_itemCheckScene?.Instantiate() is not ItemDataCheck check)
        {
            errors.Add($"проверочная сцена {ItemDataCheckScene} не создалась: предметы не проверены.");
            return;
        }

        try
        {
            foreach (string failure in check.RunChecks(data.FreshDatabase(), data.FreshLootMap(), data.ProfileRules))
                errors.Add($"проверка предметов: {failure}");
        }
        finally
        {
            check.Free();
        }
    }
}
