using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Items;
using Game.Core.Save;
using Game.Items;
using Game.Shared;

namespace Game.DevTools;

/// <summary>
/// Правила класса героя перед записью из админки: то, что видно по самим данным класса и предметов, с текстами для
/// того, кто правит. Проверяются все классы списка, а не только изменённые: правка базы предмета тоже может оставить
/// класс без стартового оружия. Остальное (новая игра за класс собирается, базы характеристик, блок щитом только
/// у класса со слотом щита) проверяет <see cref="ItemDataCheck"/>.
/// <para>
/// Класс без стартового оружия — не ошибка, а пометка (<see cref="AdminData"/>): копия класса создаётся раньше
/// своего оружия, иначе завести новый класс было бы не с чего начать.
/// </para>
/// </summary>
public static class AdminClassRules
{
    /// <summary>Добавляет ошибки классов в <paramref name="errors"/>.</summary>
    /// <param name="rules">Правила профиля со списком классов.</param>
    /// <param name="bases">Базы предметов: из них берутся стартовые.</param>
    /// <param name="errors">Куда добавлять.</param>
    public static void Check(ProfileRulesDef rules, IEnumerable<ItemBaseDef?> bases, List<string> errors)
    {
        List<ItemBaseDef> known = bases.OfType<ItemBaseDef>().ToList();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (HeroClassDef? def in rules.Classes)
        {
            if (def == null)
            {
                errors.Add("список классов: пустой элемент.");
                continue;
            }

            string label = $"класс {def.Id}";
            if (!DataId.IsWellFormed(def.Id))
                errors.Add($"{label}: Id пишется в snake_case, не длиннее {DataId.MaxLength} знаков.");
            if (!seen.Add(def.Id))
                errors.Add($"{label}: такой Id в списке классов уже есть.");
            if (def.SecondaryMove == null)
                errors.Add($"{label}: не задан приём на ПКМ.");
            if (def.Model == null)
                errors.Add($"{label}: не задана модель.");

            CheckStartingItem(def, def.StartingWeapon1, ItemSlot.Weapon, "стартовое оружие 1", known, errors);
            CheckStartingItem(def, def.StartingWeapon2, ItemSlot.Weapon, "стартовое оружие 2", known, errors);
            CheckStartingItem(def, def.StartingShield, ItemSlot.Shield, "стартовый щит", known, errors);
            if (!def.HasShieldSlot && !string.IsNullOrWhiteSpace(def.StartingShield))
                errors.Add($"{label}: задан стартовый щит, а слота щита у класса нет.");
        }

        if (rules.FindClass(rules.DefaultClass) == null)
            errors.Add($"класса по умолчанию «{rules.DefaultClass}» нет в списке классов.");
    }

    private static void CheckStartingItem(HeroClassDef def, string baseId, ItemSlot slot, string what,
        List<ItemBaseDef> bases, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(baseId))
            return;
        ItemBaseDef? item = bases.Find(b => b.Id == baseId);
        if (item == null)
            errors.Add($"класс {def.Id}: {what} — базы «{baseId}» нет в списке предметов.");
        else if (item.Slot != slot)
            errors.Add($"класс {def.Id}: {what} — у базы {baseId} другой слот.");
        else if (item.HeroClass != def.Id)
            errors.Add($"класс {def.Id}: {what} — база {baseId} принадлежит классу «{item.HeroClass}».");
    }
}
