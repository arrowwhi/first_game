using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>Общая проверка словаря «редкость → вес» для правил магазина и ступеней сложности.</summary>
// internal — видно только внутри сборки Game.Core, примерно как функция в безымянном namespace .cpp-файла,
// только на всю библиотеку.
internal static class RarityWeightCheck
{
    /// <summary>
    /// Проверяет веса по тем же правилам, что <see cref="ItemGenerator.RollRarity"/>, но сразу при создании правил,
    /// и возвращает свою копию. Ключи — редкости из перечисления, веса конечные и не меньше нуля, хотя бы один больше нуля.
    /// </summary>
    public static Dictionary<Rarity, float> Copy(IReadOnlyDictionary<Rarity, float> weights, string paramName)
    {
        ArgumentNullException.ThrowIfNull(weights, paramName);

        var copy = new Dictionary<Rarity, float>();
        bool anyPositive = false;
        foreach ((Rarity rarity, float weight) in weights)
        {
            if (!Enum.IsDefined(rarity))
                throw new ArgumentOutOfRangeException(paramName, rarity, "Неизвестная редкость.");
            // NaN не больше и не меньше нуля, поэтому его ловит первая проверка; бесконечность — вторая.
            if (!(weight >= 0f) || !float.IsFinite(weight))
                throw new ArgumentOutOfRangeException(paramName, weight, $"Вес {rarity} должен быть конечным и не меньше нуля.");
            anyPositive |= weight > 0f;
            copy[rarity] = weight;
        }

        if (!anyPositive)
            throw new ArgumentException("Хотя бы у одной редкости вес должен быть больше нуля.", paramName);
        return copy;
    }
}
