namespace Game.Core.Abilities;

/// <summary>
/// Числовые усиления одной применяемой способности в заходе («мешок множителей»): по каждому параметру
/// (<see cref="ActiveParam"/>) — сумма долей взятых усилений. Итог параметра = база × (1 + сумма), но не меньше
/// <see cref="MinFactor"/> × база: перезарядка и цена не уходят в ноль и ниже, сколько бы усилений ни взяли.
/// Доли складываются, а не перемножаются — как проценты у характеристик (<c>Stat</c>).
/// </summary>
/// <remarks>
/// Каждая доля висит с источником (обычно — эффект усиления): снять все доли источника разом —
/// <see cref="RemoveBySource"/>, сравнение по ссылке. Так одно взятие — одна запись, а снятие усиления
/// не трогает чужие.
/// </remarks>
public sealed class ActiveUpgrades
{
    /// <summary>
    /// Нижний предел множителя: итог не меньше 20% базы. Это защита от нуля и отрицательных чисел, а не баланс:
    /// при нынешних данных (три взятия по −10%) до неё далеко.
    /// </summary>
    public const float MinFactor = 0.2f;

    // Запись: параметр, доля и источник. record struct — неизменяемая структура-значение, как struct с const-полями.
    private readonly record struct Entry(ActiveParam Param, float Percent, object Source);

    private readonly List<Entry> _entries = new();

    /// <summary>Сколько записей сейчас. Для проверок.</summary>
    public int Count => _entries.Count;

    /// <summary>Добавляет долю <paramref name="percent"/> к параметру: 0,15 — +15%, −0,1 — −10%.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Неизвестный параметр или доля не конечная.</exception>
    /// <exception cref="ArgumentNullException">Источник равен <c>null</c>.</exception>
    public void Add(ActiveParam param, float percent, object source)
    {
        if (!Enum.IsDefined(param))
            throw new ArgumentOutOfRangeException(nameof(param), param, "Неизвестный параметр применяемой.");
        if (!float.IsFinite(percent))
            throw new ArgumentOutOfRangeException(nameof(percent), percent, "Доля должна быть конечной.");
        ArgumentNullException.ThrowIfNull(source);

        _entries.Add(new Entry(param, percent, source));
    }

    /// <summary>Снимает все доли этого источника. Возвращает, сколько снято.</summary>
    public int RemoveBySource(object source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // ReferenceEquals — сравнение адресов, как == у указателей в C++: два разных эффекта с равными полями различаются.
        return _entries.RemoveAll(entry => ReferenceEquals(entry.Source, source));
    }

    /// <summary>Сумма долей параметра; без усилений 0.</summary>
    public float Sum(ActiveParam param)
    {
        float sum = 0f;
        foreach (Entry entry in _entries)
        {
            if (entry.Param == param)
                sum += entry.Percent;
        }
        return sum;
    }

    /// <summary>Множитель параметра: 1 + сумма долей, не меньше <see cref="MinFactor"/>.</summary>
    public float Factor(ActiveParam param) => Math.Max(1f + Sum(param), MinFactor);

    /// <summary>Итог параметра: <paramref name="baseValue"/> × <see cref="Factor"/>.</summary>
    public float Apply(ActiveParam param, float baseValue) => baseValue * Factor(param);
}
