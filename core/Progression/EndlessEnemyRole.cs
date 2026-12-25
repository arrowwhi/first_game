namespace Game.Core.Progression;

/// <summary>
/// Роль врага в бесконечном режиме (PLAN.md, шаг 14): обычный, элита (с глубины <see cref="EndlessRulesSpec.EliteFromDepth"/>)
/// или босс (в каждой <see cref="EndlessRulesSpec.BossPeriod"/>-й комнате).
/// Числа явные: в .tres хранится число, значения не переставлять и не переиспользовать.
/// </summary>
public enum EndlessEnemyRole
{
    Regular = 1,
    Elite = 2,
    Boss = 3,
}
