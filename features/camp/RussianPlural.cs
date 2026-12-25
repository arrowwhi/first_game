using System;

namespace Game.Camp;

/// <summary>
/// Форма слова при числе по правилам русского языка: «1 комната», «2 комнаты», «5 комнат». Сами формы — в данных
/// экрана (строки <c>[Export]</c>), здесь только выбор одной из трёх.
/// </summary>
public static class RussianPlural
{
    /// <summary>
    /// Выбирает форму для числа <paramref name="count"/>: оканчивается на 1 (кроме 11) — <paramref name="one"/>,
    /// на 2–4 (кроме 12–14) — <paramref name="few"/>, остальные (0, 5–20, 25…) — <paramref name="many"/>.
    /// Знак числа не важен.
    /// </summary>
    public static string Choose(int count, string one, string few, string many)
    {
        // long: Math.Abs(int.MinValue) не помещается в int и бросает исключение.
        long n = Math.Abs((long)count) % 100;
        if (n is >= 11 and <= 14)
            return many;
        // switch-выражение с образцами: как цепочка if, но значение возвращается сразу.
        return (n % 10) switch
        {
            1 => one,
            >= 2 and <= 4 => few,
            _ => many,
        };
    }
}
