using System;
using Game.Core.Abilities;

namespace Game.Abilities;

/// <summary>
/// Эффект применяемой способности (слоты Q и E): цена в мане, перезарядка и само применение.
/// Общие проверки (заход идёт, герой жив, слот не на перезарядке, маны хватает), трату маны и отсчёт перезарядки
/// делает <see cref="RunAbilitiesController"/>; наследник отвечает только на вопросы «можно ли сейчас»
/// (<see cref="CanActivate"/>) и «что сделать» (<see cref="Activate"/>).
/// </summary>
/// <remarks>
/// Числовые усиления (<see cref="ActiveUpgradeDef"/>) складывают доли в общий «мешок множителей»
/// <see cref="Upgrades"/> (объект Core <see cref="ActiveUpgrades"/>). Наследник отдаёт только базовые числа из своего
/// ресурса (<see cref="BaseManaCost"/>, <see cref="BaseCooldown"/>) и читает итоговые через <see cref="Scaled"/>:
/// урон, радиус, длительность. Цена и перезарядка считаются здесь, поэтому HUD и контроллер видят итог.
/// </remarks>
public abstract class ActiveAbilityEffect : AbilityEffect
{
    protected ActiveAbilityEffect(AbilityDef def)
        : base(def)
    {
    }

    /// <summary>
    /// Доли числовых усилений этой применяемой. Пишут в него эффекты усилений (источник — сам эффект усиления),
    /// читает наследник через <see cref="Scaled"/>.
    /// </summary>
    public ActiveUpgrades Upgrades { get; } = new();

    /// <summary>
    /// Цена в мане с учётом усилений, округлённая вверх до целого: 25 × 0,85 = 21,25 → 22. Одно число и для проверки
    /// «хватает ли маны», и для показа в HUD: иначе HUD писал бы «21», а при 21,1 маны способность не срабатывала бы.
    /// </summary>
    // Допуск ManaCostRoundingSlack срезает ошибку float: 20 × 0,55 может дать 11,0000005, а это должно остаться 11.
    public float ManaCost => MathF.Ceiling(Scaled(ActiveParam.ManaCost, BaseManaCost) - ManaCostRoundingSlack);

    /// <summary>Сколько ошибки округления float не считается за лишнюю единицу маны при округлении вверх.</summary>
    private const float ManaCostRoundingSlack = 0.001f;

    /// <summary>Перезарядка после применения с учётом усилений, с.</summary>
    public float Cooldown => Scaled(ActiveParam.Cooldown, BaseCooldown);

    /// <summary>Цена в мане из ресурса, без усилений.</summary>
    protected abstract float BaseManaCost { get; }

    /// <summary>Перезарядка из ресурса, без усилений, с.</summary>
    protected abstract float BaseCooldown { get; }

    /// <summary>Множитель параметра от взятых усилений: 1 — усилений нет. Для HUD и проверок.</summary>
    public float Factor(ActiveParam param) => Upgrades.Factor(param);

    /// <summary>Итог параметра: базовое число из ресурса × множитель усилений.</summary>
    protected float Scaled(ActiveParam param, float baseValue) => Upgrades.Apply(param, baseValue);

    /// <summary>
    /// Можно ли применить сейчас по причинам самой способности (например, в данных не задана сцена снаряда
    /// или здоровье уже полное). false — мана не тратится, перезарядка не идёт. По умолчанию можно.
    /// </summary>
    public virtual bool CanActivate() => true;

    /// <summary>Применить. Мана уже потрачена, перезарядка уже пошла.</summary>
    public abstract void Activate();
}
