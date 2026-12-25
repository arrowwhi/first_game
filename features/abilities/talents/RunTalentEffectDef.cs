using Game.Shared;

namespace Game.Abilities;

/// <summary>
/// Эффект узла дерева талантов в данных: подресурс узла (<see cref="TalentNodeDef.Effect"/>). Как у способности
/// (<see cref="AbilityDef"/>), ресурс только читается, а состояние захода живёт в объекте <see cref="TalentEffect"/>,
/// который он создаёт. Игровых чисел здесь нет: они в узле, рядом с описанием.
/// </summary>
public abstract partial class RunTalentEffectDef : TalentEffectDef
{
    /// <summary>Новый эффект на один заход.</summary>
    public abstract TalentEffect CreateEffect();
}
