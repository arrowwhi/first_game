namespace Game.Core.Progression;

/// <summary>
/// Группа врагов одной комнаты: <see cref="Count"/> врагов <see cref="EnemyId"/>, первый появляется через
/// <see cref="StartDelay"/> секунд от начала волны, следующие — с шагом <see cref="SpawnInterval"/> секунд.
/// </summary>
/// <param name="EnemyId">Id врага (<see cref="EndlessEnemySpec.EnemyId"/>).</param>
/// <param name="Count">Сколько врагов в группе.</param>
/// <param name="StartDelay">Задержка появления первого врага группы от начала волны, с.</param>
/// <param name="SpawnInterval">Шаг появления врагов внутри группы, с.</param>
public sealed record EncounterGroup(string EnemyId, int Count, float StartDelay, float SpawnInterval);
