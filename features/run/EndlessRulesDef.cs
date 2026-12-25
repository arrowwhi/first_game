using System.Collections.Generic;
using Game.Core.Progression;
using Game.Shared;
using Godot;

namespace Game.Run;

/// <summary>
/// Числа бесконечного режима (PLAN.md, шаг 14; DESIGN.md, §3.1): враги с ценой, глубиной и ролью, бюджет комнаты,
/// потолок врагов, период босса, глубина элиты, длина ступени, рост за последней ступенью, расписание групп
/// и веса числа выходов. Экземпляр лежит в data/levels/endless/, уровень ссылается на него полем
/// <see cref="LevelDef.Endless"/>. В Core уходит через <see cref="ToSpec"/> как <see cref="EndlessRulesSpec"/>;
/// правила по глубине считает <see cref="EndlessRules"/>. Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class EndlessRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Враги режима. Порядок важен для повторяемости: при одном зерне тот же порядок даёт тот же состав.</summary>
    [Export] public Godot.Collections.Array<EndlessEnemyDef> Enemies { get; set; } = new();

    /// <summary>Бюджет цены врагов в первой комнате.</summary>
    [Export] public int FirstRoomBudget { get; set; } = 4;

    /// <summary>Прирост бюджета за каждую следующую комнату.</summary>
    [Export] public int BudgetPerRoom { get; set; } = 2;

    /// <summary>Потолок числа врагов в комнате.</summary>
    [Export] public int MaxEnemiesPerRoom { get; set; } = 14;

    /// <summary>Каждая N-я комната с боссом; 0 — боссов нет.</summary>
    [Export] public int BossPeriod { get; set; } = 10;

    /// <summary>С какой глубины может появиться элита.</summary>
    [Export] public int EliteFromDepth { get; set; } = 5;

    /// <summary>Сколько комнат на одну ступень сложности.</summary>
    [Export] public int RoomsPerTier { get; set; } = 6;

    /// <summary>Рост множителя здоровья врагов за комнату с первой комнаты последней ступени; не меньше 1.</summary>
    [Export] public float HealthGrowthPastLastTier { get; set; } = 1.05f;

    /// <summary>Рост множителя урона врагов за комнату с первой комнаты последней ступени; не меньше 1.</summary>
    [Export] public float DamageGrowthPastLastTier { get; set; } = 1.04f;

    /// <summary>Задержка между стартами соседних групп, с.</summary>
    [Export] public float GroupDelay { get; set; } = 2f;

    /// <summary>Шаг появления врагов внутри группы, с.</summary>
    [Export] public float SpawnInterval { get; set; } = 0.6f;

    /// <summary>Веса числа выходов комнаты: элемент i — вес i + 1 выходов. Ровно три.</summary>
    [Export] public Godot.Collections.Array<float> ExitCountWeights { get; set; } = new() { 1f, 2f, 1f };

    /// <summary>
    /// Запись для Core. Id врагов читается из сцен (<see cref="EndlessEnemyDef.ReadEnemyId"/>): пустой элемент
    /// списка или сцена без Enemy и EnemyDef дают запись с пустым Id, её отвергает <see cref="EndlessRules.Validate"/>.
    /// Порядок врагов — порядок <see cref="Enemies"/>.
    /// </summary>
    public EndlessRulesSpec ToSpec()
    {
        var enemies = new List<EndlessEnemySpec>(Enemies.Count);
        foreach (EndlessEnemyDef? enemy in Enemies)
        {
            enemies.Add(enemy == null
                ? new EndlessEnemySpec("", 0, 0, EndlessEnemyRole.Regular)
                : new EndlessEnemySpec(enemy.ReadEnemyId(), enemy.Cost, enemy.MinDepth, enemy.Role));
        }

        return new EndlessRulesSpec(enemies, FirstRoomBudget, BudgetPerRoom, MaxEnemiesPerRoom, BossPeriod,
            EliteFromDepth, RoomsPerTier, HealthGrowthPastLastTier, DamageGrowthPastLastTier, GroupDelay, SpawnInterval,
            new List<float>(ExitCountWeights));
    }

    /// <summary>
    /// Ошибки данных текстом, по одной на элемент; пусто — данные верны. Для сценариев и проверки данных: ступени
    /// приходят ресурсом. Сборка захода зовёт <see cref="FindErrors"/> с правилами ступеней Core.
    /// </summary>
    public Godot.Collections.Array<string> Validate(DifficultyRulesDef difficulty)
    {
        var errors = new Godot.Collections.Array<string>();
        foreach (string error in FindErrors(difficulty.ToSpec()))
            errors.Add(error);
        return errors;
    }

    /// <summary>
    /// Ошибки данных: сцены врагов (задана, корень — Enemy с EnemyDef) и правила Core
    /// (<see cref="EndlessRules.Validate"/>: цены, глубины, роли, бюджет, босс, ступени, веса выходов).
    /// </summary>
    public IReadOnlyList<string> FindErrors(DifficultyRules difficulty)
    {
        var errors = new List<string>();
        for (int i = 0; i < Enemies.Count; i++)
        {
            EndlessEnemyDef? enemy = Enemies[i];
            if (enemy == null)
                errors.Add($"{Id}: враг {i} не задан");
            else if (enemy.EnemyScene == null)
                errors.Add($"{Id}: у врага {i} не задана сцена (EnemyScene)");
            else if (enemy.ReadEnemyId().Length == 0)
                errors.Add($"{Id}: корень сцены {enemy.EnemyScene.ResourcePath} не Enemy или у него не задан EnemyDef");
        }

        foreach (string error in new EndlessRules(ToSpec(), difficulty).Validate())
            errors.Add($"{Id}: {error}");
        return errors;
    }
}
