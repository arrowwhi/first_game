using System.Diagnostics.CodeAnalysis;
using Game.Core.Items;

namespace Game.Core.Save;

/// <summary>
/// Справочник данных предметов для загрузки: базы и бонусы по Id. Сохранение хранит только Id,
/// а числа берутся отсюда. Позже слой Godot реализует его из ресурсов <c>ItemBaseDef</c> и <c>AffixDef</c>;
/// для тестов есть <see cref="ItemCatalog"/> на словарях.
/// </summary>
// interface — как абстрактный класс C++ только с чисто виртуальными методами и без полей.
public interface IItemCatalog
{
    /// <summary>База с таким Id; <c>false</c>, если её нет.</summary>
    bool TryGetBase(string id, [MaybeNullWhen(false)] out ItemBaseSpec itemBase);

    /// <summary>Бонус с таким Id; <c>false</c>, если его нет.</summary>
    bool TryGetAffix(string id, [MaybeNullWhen(false)] out AffixSpec affix);
}
