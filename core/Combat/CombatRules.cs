namespace Game.Core.Combat;

/// <summary>Числа формулы урона. Логика принимает их как данные.</summary>
public sealed record CombatRules
{
    /// <param name="armorConstant">Броня, при которой урон уменьшается вдвое. Больше нуля.</param>
    /// <param name="critMultiplier">Во сколько раз критический удар сильнее обычного. Не меньше 1: крит не бывает слабее обычного удара.</param>
    public CombatRules(float armorConstant, float critMultiplier)
    {
        // ArgumentOutOfRangeException.ThrowIf... — готовые проверки аргументов, как assert, но работают и в релизе.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(armorConstant);
        ArgumentOutOfRangeException.ThrowIfLessThan(critMultiplier, 1f);

        ArmorConstant = armorConstant;
        CritMultiplier = critMultiplier;
    }

    // Только get, без init: выражение `with { ... }` не сможет обойти проверки конструктора.
    public float ArmorConstant { get; }

    public float CritMultiplier { get; }

    /// <summary>
    /// ЧЕРНОВЫЕ числа, баланс не выбран: броня 100 вдвое снижает урон, крит ×2.
    /// ВРЕМЕННОЕ свойство: живёт только до появления ресурса *Def с этими числами на шаге перевода
    /// героя и врагов на характеристики. После этого игровой код берёт числа из .tres
    /// (CLAUDE.md, «Данные», правило 2), а Default не читает.
    /// </summary>
    public static CombatRules Default { get; } = new(armorConstant: 100f, critMultiplier: 2f);
}
