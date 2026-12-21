namespace Game.Core.Progression;

/// <summary>
/// Золото героя (DESIGN.md, 9): одна валюта, количество не меньше нуля.
/// Отказ (не хватает золота) возвращается как <c>false</c> и ничего не меняет.
/// </summary>
public sealed class Wallet
{
    /// <param name="amount">Сколько золота уже есть, например из сохранения. Не меньше нуля.</param>
    /// <exception cref="ArgumentOutOfRangeException">Количество отрицательное.</exception>
    public Wallet(int amount = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        Amount = amount;
    }

    /// <summary>Количество изменилось; аргумент — новое количество. Сумма 0 события не даёт.</summary>
    public event Action<int>? Changed;

    public int Amount { get; private set; }

    /// <summary>Хватает ли золота на трату <paramref name="cost"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Сумма отрицательная.</exception>
    public bool CanAfford(int cost)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cost);
        return cost <= Amount;
    }

    /// <summary>Добавляет золото.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Сумма отрицательная.</exception>
    /// <exception cref="OverflowException">Итог не помещается в <c>int</c>; количество не меняется.</exception>
    public void Add(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (amount == 0)
            return;

        // checked — переполнение бросает исключение, а не заворачивается в отрицательное число, как в C++.
        Amount = checked(Amount + amount);
        Changed?.Invoke(Amount);
    }

    /// <summary>Тратит золото. Отказ, если его меньше <paramref name="cost"/>.</summary>
    /// <returns><c>true</c> — потрачено, <c>false</c> — не хватает, ничего не изменилось.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Сумма отрицательная.</exception>
    public bool TrySpend(int cost)
    {
        if (!CanAfford(cost))
            return false;
        if (cost == 0)
            return true;

        Amount -= cost;
        Changed?.Invoke(Amount);
        return true;
    }
}
