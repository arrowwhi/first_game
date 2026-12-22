namespace Game.Core.Items;

/// <summary>
/// Как разложить выпавшее золото на монеты (DESIGN.md, 8: золото выпадает монетами). Монет не больше заданного
/// числа, золото делится между ними поровну; остаток деления достаётся первым монетам по одной единице.
/// </summary>
public static class CoinSplit
{
    /// <summary>
    /// Сколько золота в каждой монете. Монет <c>min(gold, maxCoins)</c>: каждая весит хотя бы 1, пустых не бывает.
    /// Сумма всех монет равна <paramref name="gold"/>; первые монеты тяжелее последних не больше чем на 1.
    /// При <paramref name="gold"/> = 0 — пустой массив.
    /// </summary>
    /// <param name="gold">Сколько золота выпало. Не меньше нуля.</param>
    /// <param name="maxCoins">Наибольшее число монет. Не меньше 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">Золото отрицательное или монет меньше одной.</exception>
    public static int[] Split(int gold, int maxCoins)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(gold);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCoins, 1);

        int count = Math.Min(gold, maxCoins);
        var coins = new int[count];
        if (count == 0)
            return coins;

        // Целочисленное деление и остаток, как в C++: 12 золота на 5 монет — по 2 и остаток 2, итог [3, 3, 2, 2, 2].
        int each = gold / count;
        int remainder = gold % count;
        for (int i = 0; i < count; i++)
            coins[i] = each + (i < remainder ? 1 : 0);
        return coins;
    }
}
