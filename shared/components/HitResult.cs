namespace Game.Shared;

/// <summary>
/// Итог удара по зоне получения урона (HurtboxComponent.TakeHitDetailed): сколько дошло до здоровья
/// и сколько поглотил перехватчик (щит). Оба 0 — удар не прошёл: владелец мёртв или урон не положительный.
/// </summary>
// readonly record struct — неизменяемая структура-значение с полями из скобок, как struct с const-полями в C++.
public readonly record struct HitResult(float Dealt, float Absorbed)
{
    /// <summary>Урон дошёл до здоровья (больше 0).</summary>
    public bool IsDealt => Dealt > 0f;

    /// <summary>Перехватчик поглотил весь удар: до здоровья не дошло ничего.</summary>
    public bool IsFullyAbsorbed => Dealt <= 0f && Absorbed > 0f;
}
