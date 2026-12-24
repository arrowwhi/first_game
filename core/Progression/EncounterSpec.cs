namespace Game.Core.Progression;

/// <summary>
/// Состав одной комнаты бесконечного режима (<see cref="EndlessRules.EncounterAt"/>): группы врагов, множители их
/// здоровья и урона на этой глубине и признак комнаты с боссом. Волна «на лету» для <c>WaveSpawner.StartEncounter</c>.
/// </summary>
/// <param name="Groups">Группы врагов по порядку появления.</param>
/// <param name="HealthMultiplier">Множитель здоровья врагов.</param>
/// <param name="DamageMultiplier">Множитель урона врагов.</param>
/// <param name="IsBoss">Комната с боссом (<see cref="EndlessRules.IsBossRoom"/>).</param>
// Сравнение записи по значению сравнивает список Groups по ссылке.
public sealed record EncounterSpec(IReadOnlyList<EncounterGroup> Groups, float HealthMultiplier, float DamageMultiplier, bool IsBoss);
