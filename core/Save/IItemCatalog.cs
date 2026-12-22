using System.Diagnostics.CodeAnalysis;
using Game.Core.Items;

namespace Game.Core.Save;

/// <summary>
/// Справочник данных предметов для загрузки: базы, бонусы и именные предметы по Id. Сохранение хранит только Id,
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

    /// <summary>
    /// Именной предмет с таким Id; <c>false</c>, если его нет. Загрузка по нему только проверяет, что именной
    /// ещё есть в данных: база и бонусы берутся из сохранения, как у обычного предмета.
    /// <para>
    /// Метод с телом по умолчанию: справочник, написанный до именных, компилируется без правок и отвечает «нет такого»
    /// (именные предметы из файла тогда пропускаются с предупреждением). В C++ это виртуальная функция с реализацией
    /// в базовом классе, а не чисто виртуальная. Вызывается только через интерфейс: у класса-наследника, который
    /// метод не переопределил, его не видно.
    /// </para>
    /// </summary>
    bool TryGetNamed(string id, [MaybeNullWhen(false)] out NamedItemSpec named)
    {
        named = null;
        return false;
    }
}
