using System;
using System.Linq;
using Game.Camp;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена экрана характеристик (<see cref="StatsScreen"/>). Собирает свой профиль героя из настоящих правил
/// (data/progression/profile_rules.tres): несколько свободных очков, одно уже применённое очко и пара надетых
/// предметов из data/items/, чтобы предпросмотр показывал и модификаторы экипировки. Профиль отдаёт экрану
/// через <see cref="StatsScreen.Setup"/>. Кнопки «Дать опыт» и «Дать уровень» начисляют опыт профилю.
/// <para>
/// Автозагрузку <c>Session</c> сцена не читает и ничего не сохраняет: профиль живёт только в ней.
/// </para>
/// В игру не входит. Запуск: godot-mono --path . res://features/dev_tools/stats_screen_test.tscn
/// </summary>
public partial class StatsScreenTest : Control
{
    [Export] private ProfileRulesDef _profileRules = null!;
    [Export] private ItemDatabaseDef _database = null!;

    [ExportGroup("Узлы")]
    [Export] private StatsScreen _screen = null!;
    [Export] private Button _giveExperienceButton = null!;
    [Export] private Button _giveLevelButton = null!;
    [Export] private Label _status = null!;

    /// <summary>Опыт при запуске: 350 по level_rules.tres (100 + 250) — уровень 3 и 6 свободных очков.</summary>
    [ExportGroup("Профиль")]
    [Export] private int _startExperience = 350;

    /// <summary>Сколько свободных очков сразу применить в Выносливость: показать, что их экран не снимает.</summary>
    [Export] private int _startEndurance = 1;

    /// <summary>Сколько опыта даёт кнопка «Дать опыт».</summary>
    [Export] private int _experienceStep = 250;

    /// <summary>Id баз надетых предметов: оружие ближнего боя, щит, шлем.</summary>
    [Export] private string[] _equippedBases = ["sword", "wooden_shield", "iron_helmet"];

    [Export] private Rarity _equippedRarity = Rarity.Rare;
    [Export] private int _equippedLevel = 2;
    [Export] private int _seed = 2026;

    private HeroProfile _profile = null!;
    private int _appliedCount;

    /// <summary>Профиль сцены. Для проверок из C#: из GDScript объекты Core не видны.</summary>
    public HeroProfile Profile => _profile;

    /// <summary>Экран на сцене. Для проверок скриптом.</summary>
    public StatsScreen Screen => _screen;

    public int Level => _profile.HeroLevel.Level;

    public int Experience => _profile.HeroLevel.Experience;

    public int ExperienceToNext => _profile.HeroLevel.ExperienceToNext;

    public int UnspentPoints => _profile.HeroLevel.UnspentPoints;

    /// <summary>Сколько раз пришёл сигнал <c>AllocationApplied</c>.</summary>
    public int AppliedCount => _appliedCount;

    /// <summary>Аргумент последнего <c>AllocationApplied</c>; 0 — сигнала не было.</summary>
    public int LastAppliedPoints { get; private set; }

    /// <summary>Применённые очки профиля в основной (число <c>StatId</c>).</summary>
    public int AllocatedTo(int stat) => _profile.HeroLevel.AllocatedTo((StatId)stat);

    /// <summary>Итог характеристики профиля (число <c>StatId</c>).</summary>
    public float StatValue(int stat) => _profile.Stats.Get((StatId)stat);

    public override void _Ready()
    {
        _profile = new HeroProfile(_profileRules.ToSpec());
        _profile.HeroLevel.AddExperience(_startExperience);
        if (_startEndurance > 0)
            _profile.HeroLevel.TryAllocate(StatId.Endurance, _startEndurance);

        var rng = new Random(_seed);
        foreach (string baseId in _equippedBases)
        {
            ItemBaseSpec itemBase = _database.BaseSpecs().First(b => b.Id == baseId);
            ItemInstance item = ItemGenerator.Generate(itemBase, _equippedLevel, _equippedRarity, _database.AffixesFor(itemBase), rng);
            EquipSlot slot = Enum.GetValues<EquipSlot>().First(s => s.Accepts(item.Slot));
            _profile.Equipment.TryEquip(item, slot, out _);
        }

        _screen.Setup(_profile);
        // Экран — ребёнок сцены и живёт столько же: отписка не нужна.
        _screen.AllocationApplied += OnAllocationApplied;
        _giveExperienceButton.Text = $"Дать опыт +{_experienceStep}";
        _giveExperienceButton.Pressed += () => GiveExperience();
        _giveLevelButton.Pressed += () => GiveLevel();
        _status.Text = "Профиль только в этой сцене, на диск ничего не пишется.";
    }

    /// <summary>Начисляет <see cref="_experienceStep"/> опыта. Возвращает, сколько уровней получено.</summary>
    public int GiveExperience() => Report(_profile.HeroLevel.AddExperience(_experienceStep));

    /// <summary>Начисляет ровно столько опыта, сколько не хватает до следующего уровня.</summary>
    public int GiveLevel()
    {
        HeroLevel level = _profile.HeroLevel;
        return Report(level.AddExperience(level.ExperienceToNext - level.Experience));
    }

    private int Report(int levels)
    {
        _status.Text = levels > 0
            ? $"Новых уровней: {levels}, свободных очков: {_profile.HeroLevel.UnspentPoints}."
            : $"Опыт: {_profile.HeroLevel.Experience} / {_profile.HeroLevel.ExperienceToNext}.";
        return levels;
    }

    private void OnAllocationApplied(int points)
    {
        _appliedCount++;
        LastAppliedPoints = points;
        // Здесь лагерь вызвал бы Session.Save(). Тестовая сцена только пишет строку.
        _status.Text = $"Применено очков: {points}. Лагерь сохранил бы игру.";
    }
}
