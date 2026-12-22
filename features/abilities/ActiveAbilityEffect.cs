namespace Game.Abilities;

/// <summary>
/// Эффект применяемой способности (слоты Q и E): цена в мане, перезарядка и само применение.
/// Общие проверки (заход идёт, герой жив, слот не на перезарядке, маны хватает), трату маны и отсчёт перезарядки
/// делает <see cref="RunAbilitiesController"/>; наследник отвечает только на вопросы «можно ли сейчас»
/// (<see cref="CanActivate"/>) и «что сделать» (<see cref="Activate"/>).
/// </summary>
public abstract class ActiveAbilityEffect : AbilityEffect
{
    protected ActiveAbilityEffect(AbilityDef def)
        : base(def)
    {
    }

    /// <summary>Цена в мане.</summary>
    public abstract float ManaCost { get; }

    /// <summary>Перезарядка после применения, с.</summary>
    public abstract float Cooldown { get; }

    /// <summary>
    /// Можно ли применить сейчас по причинам самой способности (например, в данных не задана сцена снаряда).
    /// false — мана не тратится, перезарядка не идёт. По умолчанию можно.
    /// </summary>
    public virtual bool CanActivate() => true;

    /// <summary>Применить. Мана уже потрачена, перезарядка уже пошла.</summary>
    public abstract void Activate();
}
