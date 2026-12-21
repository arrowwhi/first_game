namespace Game.Core.Combat;

/// <summary>Числа формулы урона. Логика принимает их как данные.</summary>
public sealed record CombatRules
{
    /// <param name="armorConstant">Броня, при которой урон уменьшается вдвое. Больше нуля.</param>
    /// <param name="critMultiplier">Во сколько раз критический удар сильнее обычного. Не меньше нуля.</param>
    public CombatRules(float armorConstant, float critMultiplier)
    {
        // ArgumentOutOfRangeException.ThrowIf... — готовые проверки аргументов, как assert, но работают и в релизе.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(armorConstant);
        ArgumentOutOfRangeException.ThrowIfNegative(critMultiplier);

        ArmorConstant = armorConstant;
        CritMultiplier = critMultiplier;
    }

    // Только get, без init: выражение `with { ... }` не сможет обойти проверки конструктора.
    public float ArmorConstant { get; }

    public float CritMultiplier { get; }

    /// <summary>ЧЕРНОВЫЕ числа, баланс не выбран: броня 100 вдвое снижает урон, крит ×2.</summary>
    public static CombatRules Default { get; } = new(armorConstant: 100f, critMultiplier: 2f);
}
