using System.Globalization;
using System.Text.RegularExpressions;

namespace Game.Core.Talents;

/// <summary>
/// Подстановка чисел узла в его описание: числа лежат в данных один раз, и текст не расходится с ними.
/// <c>{heal}</c> — число как есть, <c>{heal%}</c> — доля, умноженная на 100 (знак «%» пишется в тексте).
/// Без ранга подставляются значения всех рангов через « / » («2 / 4 / 6»), с рангом — одно.
/// </summary>
public static partial class TalentText
{
    // Запись чисел как в остальном интерфейсе: десятичная запятая. Своя, а не ru-RU: без зависимости от данных ОС.
    private static readonly NumberFormatInfo Numbers = new() { NumberDecimalSeparator = ",", NegativeSign = "\u2212" };

    // {имя} или {имя%}. Всё, что в фигурных скобках, — подстановка: опечатка даёт ошибку, а не остаётся в тексте.
    [GeneratedRegex(@"\{([^{}%]*)(%?)\}")]
    private static partial Regex Placeholder();

    /// <summary>Текст описания с числами узла.</summary>
    /// <param name="template">Описание с подстановками.</param>
    /// <param name="node">Узел, откуда числа.</param>
    /// <param name="rank">Ранг, 1–<see cref="TalentNodeSpec.Ranks"/>; 0 — все ранги через « / ».</param>
    /// <exception cref="ArgumentNullException">Текст или узел равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">В тексте есть имя, которого нет у узла.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Ранг вне допустимого.</exception>
    public static string Format(string template, TalentNodeSpec node, int rank = 0)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(node);
        if (rank < 0 || rank > node.Ranks)
            throw new ArgumentOutOfRangeException(nameof(rank), rank, $"Ранг узла {node.Id}: нужно от 0 до {node.Ranks}.");

        // Лямбда зовётся на каждое совпадение, как callback у std::regex-итератора; возвращает замену.
        return Placeholder().Replace(template, match =>
        {
            string name = match.Groups[1].Value;
            float scale = match.Groups[2].Length > 0 ? 100f : 1f;
            IEnumerable<float> values = rank == 0 ? node.Values(name) : [node.ValueAt(name, rank)];
            return string.Join(" / ", values.Select(value => (value * scale).ToString("0.##", Numbers)));
        });
    }
}
