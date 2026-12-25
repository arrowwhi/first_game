using System.Linq;
using Game.Camp;
using Game.Core.Progression;
using Game.Core.Talents;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена вкладки «Таланты» (<see cref="TalentsScreen"/>). Собирает свой профиль из настоящих правил
/// (data/progression/profile_rules.tres) и отдаёт его экрану через <see cref="TalentsScreen.Setup"/>. Кнопки внизу:
/// «Дать уровень» (одно очко талантов), смена класса по кругу, профиль без классов (экран показывает заглушку).
/// <para>
/// Автозагрузку <c>Session</c> сцена не читает и ничего не сохраняет: профиль живёт только в ней.
/// </para>
/// В игру не входит. Запуск: godot-mono --path . res://features/dev_tools/talents_screen_test.tscn
/// </summary>
public partial class TalentsScreenTest : Control
{
    [Export] private ProfileRulesDef _profileRules = null!;
    [Export] private ItemDatabaseDef _database = null!;

    [ExportGroup("Узлы")]
    [Export] private TalentsScreen _screen = null!;
    [Export] private Button _giveLevelButton = null!;
    [Export] private Button _nextClassButton = null!;
    [Export] private Button _noTreeButton = null!;
    [Export] private Label _status = null!;

    /// <summary>Уровень героя при запуске: очков талантов на одно меньше.</summary>
    [ExportGroup("Профиль")]
    [Export] private int _startLevel = 6;

    private HeroProfile _profile = null!;

    /// <summary>Экран на сцене. Для проверок скриптом.</summary>
    public TalentsScreen Screen => _screen;

    /// <summary>Сколько раз пришёл сигнал <c>LoadoutChanged</c>. Для проверок скриптом.</summary>
    public int ChangedCount { get; private set; }

    /// <summary>Id класса профиля; пусто — без класса. Для проверок скриптом.</summary>
    public string HeroClass => _profile.Class;

    /// <summary>
    /// Раскладка одной строкой: «free=1 branch=mage_fire flame=1 heat=2», узлы по Id; пусто — дерева нет.
    /// Для проверок скриптом: объекты Core из GDScript не видны.
    /// </summary>
    public string Loadout => _profile.Talents is not { } talents
        ? ""
        : $"free={talents.FreePoints} branch={talents.ChosenBranch}" + string.Concat(talents.Ranks
            .OrderBy(pair => pair.Key, System.StringComparer.Ordinal).Select(pair => $" {pair.Key}={pair.Value}"));

    public override void _Ready()
    {
        // Экран и кнопки — дети сцены и живут столько же: отписка не нужна.
        _screen.LoadoutChanged += OnLoadoutChanged;
        _giveLevelButton.Pressed += GiveLevel;
        _nextClassButton.Pressed += NextClass;
        _noTreeButton.Pressed += UseProfileWithoutTree;
        UseProfile(new HeroProfile(_profileRules.ToSpec()));
        _status.Text = "Профиль только в этой сцене, на диск ничего не пишется.";
    }

    /// <summary>Поднимает герою уровень: одно очко талантов.</summary>
    public void GiveLevel()
    {
        HeroLevel level = _profile.HeroLevel;
        level.AddExperience(level.ExperienceToNext - level.Experience);
        _status.Text = $"Уровень {level.Level}.";
    }

    /// <summary>Меняет класс на следующий в списке правил, как это делает лагерь.</summary>
    public void NextClass()
    {
        string[] ids = _profile.Rules.Classes.Select(spec => spec.Class).ToArray();
        if (ids.Length == 0)
        {
            // Профиль без классов: возвращаемся к обычному.
            UseProfile(new HeroProfile(_profileRules.ToSpec()));
            return;
        }

        string next = ids[(System.Array.IndexOf(ids, _profile.Class) + 1) % ids.Length];
        _status.Text = $"Смена класса на {next}: {_profile.TryChangeClass(next, _database.BuildCatalog())}.";
    }

    /// <summary>Новый профиль без классов: дерева талантов у него нет.</summary>
    public void UseProfileWithoutTree()
    {
        ProfileRules rules = _profileRules.ToSpec();
        UseProfile(new HeroProfile(new ProfileRules(rules.Stats, rules.Levels, rules.Difficulty, rules.BackpackCapacity)));
        _status.Text = "Профиль без класса: дерева нет.";
    }

    private void UseProfile(HeroProfile profile)
    {
        _profile = profile;
        while (profile.HeroLevel.Level < _startLevel)
            profile.HeroLevel.AddExperience(profile.HeroLevel.ExperienceToNext - profile.HeroLevel.Experience);
        _screen.Setup(profile, _profileRules.Classes);
    }

    private void OnLoadoutChanged()
    {
        ChangedCount++;
        // Здесь лагерь вызвал бы Session.Save(). Тестовая сцена только пишет строку.
        _status.Text = $"Раскладка: {Loadout}. Лагерь сохранил бы игру.";
    }
}
