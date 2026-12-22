using Godot;

namespace Game.Abilities;

/// <summary>
/// Общая часть эффекта усиления: при подключении находит эффект своей применяемой (Id в <see cref="AbilityDef.Upgrades"/>)
/// через <see cref="AbilityContext.FindEffect"/> и отдаёт его наследнику; при отключении — тоже. Наследник
/// (<see cref="ActiveUpgradeEffect"/> и механические усиления) пишет только «что сделать с применяемой».
/// </summary>
/// <remarks>
/// Применяемая всегда подключена раньше усиления: усиление нельзя взять без неё (RunAbilities.CanTake), а контроллер
/// подключает эффекты в порядке первого взятия и отключает в обратном. Не нашлась или не того типа — ошибка данных
/// (усиление ссылается не на ту применяемую): ошибка в журнале, усиление ничего не делает.
/// </remarks>
// Обобщённый класс с ограничением where — как шаблон в C++ с requires: TActive — любой наследник ActiveAbilityEffect,
// но проверяется при компиляции, а не при подстановке. В отличие от шаблона C++, код один на все TActive-ссылки.
public abstract class UpgradeEffect<TActive> : AbilityEffect
    where TActive : ActiveAbilityEffect
{
    protected UpgradeEffect(AbilityDef def)
        : base(def)
    {
    }

    /// <summary>Эффект применяемой, которую улучшает усиление; null — не подключено или не нашлась.</summary>
    protected TActive? Target { get; private set; }

    protected sealed override void OnAttached()
    {
        // as — приведение без исключения, как dynamic_cast у указателя: не тот тип — null.
        Target = Context.FindEffect(Def.Upgrades) as TActive;
        if (Target == null)
        {
            GD.PushError($"{GetType().Name}: усиление {Def.Id} не нашло эффект применяемой {Def.Upgrades} " +
                $"типа {typeof(TActive).Name}, усиление не действует.");
            return;
        }
        OnTargetAttached(Target);
    }

    protected sealed override void OnDetached()
    {
        if (Target != null)
            OnTargetDetached(Target);
        Target = null;
    }

    protected sealed override void OnTaken(int timesTaken)
    {
        // Ещё не подключён — всё за TimesTaken взятий сделает OnTargetAttached.
        if (IsAttached && Target != null)
            OnTargetTaken(Target, timesTaken);
    }

    /// <summary>Подключиться к применяемой с учётом всех <see cref="AbilityEffect.TimesTaken"/> взятий.</summary>
    protected abstract void OnTargetAttached(TActive target);

    /// <summary>Снять с применяемой всё, что повесил <see cref="OnTargetAttached"/>.</summary>
    protected abstract void OnTargetDetached(TActive target);

    /// <summary>Ещё одно взятие, пока подключён. У механических (предел 1) не бывает.</summary>
    protected virtual void OnTargetTaken(TActive target, int timesTaken)
    {
    }
}
