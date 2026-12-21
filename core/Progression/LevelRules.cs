using Game.Core.Stats;

namespace Game.Core.Progression;

/// <summary>
/// Числа уровней героя (DESIGN.md, 6.2): сколько опыта стоит следующий уровень, сколько свободных очков даёт уровень
/// и с какими основными характеристиками герой начинает. Логика принимает их как данные.
/// <para>
/// ЧЕРНОВИК формулы: стоимость растёт линейно, <c>CostToNext(L) = BaseCost + CostPerLevel × (L − 1)</c>.
/// Предельного уровня нет.
/// </para>
/// </summary>
// Класс, а не record, как StatRules: внутри словарь, а сравнение record по значению сравнило бы его по ссылке
// и только запутало бы. Свойства только get: после создания правила не меняются.
public sealed class LevelRules
{
    private readonly Dictionary<StatId, float> _startingPrimaries;

    /// <param name="baseCost">Опыт для перехода с уровня 1 на 2. Больше нуля.</param>
    /// <param name="costPerLevel">На сколько дорожает каждый следующий уровень. Не меньше нуля.</param>
    /// <param name="pointsPerLevel">Свободных очков за каждый полученный уровень. Не меньше нуля.</param>
    /// <param name="startingPrimaries">
    /// Стартовая база основных характеристик героя до раскладки очков. Не указанная основная начинается с 0.
    /// <c>null</c> — все с 0.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Число вне допустимого диапазона.</exception>
    /// <exception cref="ArgumentException">Ключ стартовой базы не основная характеристика.</exception>
    public LevelRules(int baseCost, int costPerLevel, int pointsPerLevel, IReadOnlyDictionary<StatId, float>? startingPrimaries = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(baseCost);
        ArgumentOutOfRangeException.ThrowIfNegative(costPerLevel);
        ArgumentOutOfRangeException.ThrowIfNegative(pointsPerLevel);

        // Своя копия: правила не меняются, даже если вызывающий потом поправит свой словарь.
        _startingPrimaries = new Dictionary<StatId, float>();
        if (startingPrimaries is not null)
        {
            foreach ((StatId id, float value) in startingPrimaries)
            {
                if (!id.IsPrimary())
                    throw new ArgumentException($"{id} не основная характеристика.", nameof(startingPrimaries));
                if (!float.IsFinite(value))
                    throw new ArgumentOutOfRangeException(nameof(startingPrimaries), value, $"База {id} должна быть конечной.");
                _startingPrimaries[id] = value;
            }
        }

        BaseCost = baseCost;
        CostPerLevel = costPerLevel;
        PointsPerLevel = pointsPerLevel;
    }

    public int BaseCost { get; }

    public int CostPerLevel { get; }

    public int PointsPerLevel { get; }

    /// <summary>Сколько опыта нужно, чтобы с уровня <paramref name="level"/> перейти на следующий.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1.</exception>
    /// <exception cref="OverflowException">Стоимость не помещается в <c>int</c>.</exception>
    public int CostToNext(int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        // checked — переполнение бросает исключение, а не заворачивается молча, как в C++.
        return checked(BaseCost + CostPerLevel * (level - 1));
    }

    /// <summary>Стартовая база основной характеристики; не указанная в данных — 0.</summary>
    /// <exception cref="ArgumentException">Характеристика не основная.</exception>
    public float StartingPrimary(StatId primary)
    {
        if (!primary.IsPrimary())
            throw new ArgumentException($"{primary} не основная характеристика.", nameof(primary));
        return _startingPrimaries.GetValueOrDefault(primary);
    }
}
