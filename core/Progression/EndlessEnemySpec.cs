namespace Game.Core.Progression;

/// <summary>
/// Враг, которого может прислать бесконечный режим: Id врага (<c>EnemyDef.Id</c>), цена из бюджета комнаты,
/// глубина, с которой он появляется, и роль. Конструктор ничего не проверяет: проверка — <see cref="EndlessRules.Validate"/>.
/// </summary>
/// <param name="EnemyId">Id врага; по нему слой Godot находит сцену.</param>
/// <param name="Cost">Цена из бюджета комнаты (<see cref="EndlessRules.BudgetAt"/>), больше нуля.</param>
/// <param name="MinDepth">Глубина, с которой враг может появиться, не меньше 1.</param>
/// <param name="Role">Роль врага.</param>
public sealed record EndlessEnemySpec(string EnemyId, int Cost, int MinDepth, EndlessEnemyRole Role);
