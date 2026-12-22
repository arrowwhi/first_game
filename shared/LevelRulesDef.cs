using System.Collections.Generic;
using Game.Core.Progression;
using Game.Core.Stats;
using Godot;

namespace Game.Shared;

/// <summary>
/// Числа уровней героя (DESIGN.md, 6.2): стоимость уровней, очки за уровень, стартовые основные характеристики.
/// Экземпляр лежит в data/progression/. В Core уходит через <see cref="ToSpec"/> как <see cref="LevelRules"/>.
/// Лежит в shared/: опыт будут начислять заход (за убийства) и показывать лагерь.
/// </summary>
[GlobalClass]
public partial class LevelRulesDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Опыт для перехода с уровня 1 на 2. Больше нуля.</summary>
    [Export] public int BaseCost { get; set; } = 100;

    /// <summary>На сколько дорожает каждый следующий уровень. Не меньше нуля.</summary>
    [Export] public int CostPerLevel { get; set; }

    /// <summary>Свободных очков за каждый полученный уровень. Не меньше нуля.</summary>
    [Export] public int PointsPerLevel { get; set; }

    // Отдельные поля, а не словарь: так их проще править в инспекторе, как веса в LootTableDef.
    // С шага 13 у каждого класса своя база (HeroClassDef.BaseStrength…): эти числа берут только профиль без классов
    // и герой без профиля (сцена, запущенная без Session).
    [ExportGroup("Стартовые основные")]
    [Export] public float Strength { get; set; }
    [Export] public float Agility { get; set; }
    [Export] public float Intelligence { get; set; }
    [Export] public float Endurance { get; set; }

    /// <summary>Запись для Core. Неверные числа дают исключение конструктора <see cref="LevelRules"/>.</summary>
    public LevelRules ToSpec() => new(
        BaseCost,
        CostPerLevel,
        PointsPerLevel,
        new Dictionary<StatId, float>
        {
            [StatId.Strength] = Strength,
            [StatId.Agility] = Agility,
            [StatId.Intelligence] = Intelligence,
            [StatId.Endurance] = Endurance,
        });
}
