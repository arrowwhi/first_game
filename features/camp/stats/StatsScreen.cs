using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Camp;

/// <summary>
/// Экран характеристик и уровня героя для лагеря (DESIGN.md, 6.1–6.2): уровень, полоска опыта, свободные очки,
/// раскладка очков по четырём основным и итоги производных с предпросмотром. Справа — подсказка новичку, что даёт
/// каждая основная (DESIGN.md, 11); прячет её лагерь по галочке «Подсказки управления» (<see cref="SetEffectsHintVisible"/>).
/// <para>
/// Это презентер (CLAUDE.md, «Интерфейс»). Модель — объекты Core: <see cref="HeroProfile"/> и черновик раскладки
/// <see cref="AllocationDraft"/>, который экран создаёт сам. Вид — сцена экрана: строки <see cref="PrimaryStatRow"/>
/// и <see cref="StatRow"/>, полоска опыта, кнопки. По сигналам строк и кнопок экран зовёт черновик, по событиям
/// модели (<see cref="HeroLevel.ExperienceChanged"/>, <see cref="HeroLevel.LeveledUp"/>,
/// <see cref="HeroLevel.PointsChanged"/>, <see cref="StatBlock.Changed"/>, <see cref="AllocationDraft.Changed"/>)
/// перерисовывает всё. По <see cref="HeroProfile.ClassChanged"/> черновик пересоздаётся: очки вернулись. Числа предпросмотра считает Core (<see cref="AllocationDraft.Preview"/>), экран их только пишет.
/// </para>
/// <para>
/// Какие производные видит игрок, решает класс героя (<see cref="ClassStatRelevance"/>): прочность щита — только
/// у класса со слотом щита, прочность барьера — только у класса с барьером на ПКМ, без класса — все. Это же правило
/// отбирает производные в подсказке «что дают основные». При смене класса строки и подсказка строятся заново.
/// </para>
/// <para>
/// Контракт для лагеря: модель приходит через <see cref="Setup"/>. <c>Session</c> экран не читает и не сохраняет:
/// после «Применить» он шлёт <see cref="AllocationAppliedEventHandler"/>, и сохраняет игру корень лагеря.
/// </para>
/// </summary>
public partial class StatsScreen : Control
{
    /// <summary>Раскладка применена к профилю; аргумент — сколько очков разложено.</summary>
    [Signal]
    public delegate void AllocationAppliedEventHandler(int points);

    // Желаемый порядок строк производных: по основной, от которой они считаются (DESIGN.md, 6.1), затем без связи.
    // Таблица задаёт только порядок, а не состав: состав — производные StatId, нужные классу (см. DerivedStats).
    private static readonly StatId[] PreferredDerivedOrder =
    [
        StatId.MaxHealth, StatId.HealthRegen,
        StatId.MaxMana, StatId.ManaRegen, StatId.MagicPower, StatId.BarrierCapacity,
        StatId.MeleePower, StatId.ShieldDurability,
        StatId.RangedPower, StatId.AttackSpeed,
        StatId.Armor, StatId.MoveSpeed, StatId.CritChance, StatId.ExtraLives,
    ];

    // Все производные из перечисления: новая производная StatId попадёт на экран сама. Те, что есть в таблице,
    // идут в её порядке; которых в таблице нет — в конце, по возрастанию числа. Строки получают только те,
    // что нужны классу героя (ClassStatRelevance.IsShown).
    private static readonly StatId[] DerivedStats = Enum.GetValues<StatId>()
        .Where(id => id.IsDerived())
        .OrderBy(id => Array.IndexOf(PreferredDerivedOrder, id) is var index and >= 0 ? index : int.MaxValue)
        .ThenBy(id => id)
        .ToArray();

    private static readonly StatId[] Primaries = Enum.GetValues<StatId>().Where(id => id.IsPrimary()).ToArray();

    [Export] private PackedScene _primaryRowScene = null!;
    [Export] private PackedScene _statRowScene = null!;

    [ExportGroup("Узлы")]
    [Export] private Label _levelLabel = null!;
    [Export] private ProgressBar _experienceBar = null!;
    [Export] private Label _experienceLabel = null!;
    [Export] private Label _pointsLabel = null!;
    [Export] private Container _primaryBox = null!;
    [Export] private Label _draftLabel = null!;
    [Export] private Button _applyButton = null!;
    [Export] private Button _resetButton = null!;
    [Export] private Container _derivedBox = null!;

    /// <summary>
    /// Подсказка новичку «что дают основные характеристики» в свободном столбце справа. Текст в .tscn — шаблон,
    /// {0} — строки по основным, собранные из правил характеристик профиля (<see cref="StatRules.DerivedFrom"/>).
    /// </summary>
    [Export] private Label _effectsHint = null!;

    [ExportGroup("Тексты")]
    /// <summary>Строка одной основной: {0} — её название, {1} — производные через запятую.</summary>
    [Export] private string _primaryEffectFormat = "";

    /// <summary>Между строками основных.</summary>
    [Export] private string _primaryEffectSeparator = "";

    /// <summary>
    /// Строка основной, все производные которой классу не нужны (ClassStatRelevance): {0} — её название.
    /// Основная без связей в правилах в подсказку не попадает вовсе.
    /// </summary>
    [Export] private string _primaryNoEffectFormat = "";

    private readonly Dictionary<StatId, PrimaryStatRow> _primaryRows = new();
    private readonly Dictionary<StatId, StatRow> _derivedRows = new();

    private HeroProfile? _profile;
    private AllocationDraft? _draft;

    // Шаблон подсказки из .tscn; есть ли ей что сказать; разрешил ли её лагерь (галочка «Подсказки управления»).
    private string _effectsFormat = "";
    private bool _hasEffects;
    private bool _effectsHintEnabled = true;

    // Подписан ли экран на события модели: подписка живёт, пока экран в дереве (CLAUDE.md, «Имена», правило 7).
    private bool _subscribed;

    /// <summary>Кнопка «Применить». Для проверок скриптом.</summary>
    public Button ApplyButton => _applyButton;

    /// <summary>Кнопка «Сбросить». Для проверок скриптом.</summary>
    public Button ResetButton => _resetButton;

    /// <summary>Полоска опыта. Для проверок скриптом.</summary>
    public ProgressBar ExperienceBar => _experienceBar;

    /// <summary>Свободные очки, не занятые черновиком; 0 до <see cref="Setup"/>. Для проверок скриптом.</summary>
    public int Remaining => _draft?.Remaining ?? 0;

    /// <summary>
    /// Отдаёт экрану профиль героя. Правила (уровни, характеристики) берутся из него же. Можно вызвать до входа
    /// в дерево и после; повторный вызов с другим профилем (например, после <c>Session.ProfileReplaced</c>)
    /// отписывается от старого и начинает раскладку заново.
    /// </summary>
    /// <exception cref="ArgumentNullException">Профиль равен <c>null</c>.</exception>
    public void Setup(HeroProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        Unsubscribe();
        _profile = profile;
        _draft = new AllocationDraft(profile);
        if (IsNodeReady())
        {
            BuildDerivedRows();
            FillEffectsHint();
        }
        if (IsInsideTree() && IsNodeReady())
        {
            Subscribe();
            Refresh();
        }
    }

    /// <summary>
    /// Показывать ли подсказку «что дают основные характеристики». Решает лагерь по галочке «Подсказки управления»;
    /// сам экран настроек не читает. По умолчанию показывается.
    /// </summary>
    public void SetEffectsHintVisible(bool visible)
    {
        _effectsHintEnabled = visible;
        if (IsNodeReady())
            _effectsHint.Visible = _effectsHintEnabled && _hasEffects;
    }

    /// <summary>Текст подсказки «что дают основные характеристики»; пусто — она скрыта. Для проверок скриптом.</summary>
    public string EffectsHintText => _effectsHint.Visible ? _effectsHint.Text : "";

    /// <summary>
    /// Отменяет незавершённую раскладку, как кнопка «Сбросить». Лагерь может звать его при уходе с вкладки:
    /// сам экран черновик не очищает ни при скрытии, ни при выходе из дерева.
    /// </summary>
    public void DiscardDraft() => _draft?.Clear();

    /// <summary>Сколько строк производных на экране (только нужные классу). Для проверок скриптом.</summary>
    public int DerivedRowCount => _derivedRows.Count;

    /// <summary>Строка основной характеристики (число <c>StatId</c>); <c>null</c> — нет такой. Для проверок скриптом.</summary>
    public PrimaryStatRow? PrimaryRow(int stat) => _primaryRows.GetValueOrDefault((StatId)stat);

    /// <summary>
    /// Строка производной характеристики (число <c>StatId</c>); <c>null</c> — нет такой или она не нужна классу.
    /// Для проверок скриптом.
    /// </summary>
    public StatRow? DerivedRow(int stat) => _derivedRows.GetValueOrDefault((StatId)stat);

    /// <summary>Очков черновика в основной (число <c>StatId</c>); 0 до <see cref="Setup"/>. Для проверок скриптом.</summary>
    public int PendingTo(int stat) => _draft?.PendingTo((StatId)stat) ?? 0;

    public override void _Ready()
    {
        _effectsFormat = _effectsHint.Text;
        FillEffectsHint();
        BuildPrimaryRows();
        BuildDerivedRows();
        // Кнопки — дети экрана и живут столько же: отписка не нужна.
        _applyButton.Pressed += OnApplyPressed;
        _resetButton.Pressed += OnResetPressed;

        Subscribe();
        Refresh();
    }

    public override void _EnterTree()
    {
        // Первый вход: строк ещё нет, подписку сделает _Ready. Повторный вход (экран убрали и вернули) — здесь.
        if (!IsNodeReady())
            return;
        Subscribe();
        Refresh();
    }

    public override void _ExitTree() => Unsubscribe();

    // «Сила — урон ближнего боя, прочность щита» и так по каждой основной, у которой есть связи; производные
    // отбирает класс героя (ClassStatRelevance). Правила характеристик за жизнь профиля не меняются, а класс
    // меняется только со сменой класса, после которой зовётся Setup: поэтому строится при Setup.
    private void FillEffectsHint()
    {
        var parts = new List<string>();
        if (_profile is not null)
        {
            StatRules rules = _profile.Stats.Rules;
            HeroClassSpec? heroClass = _profile.ClassSpec;
            foreach (StatId primary in Primaries)
            {
                if (rules.DerivedFrom(primary).Count == 0)
                    continue;
                IReadOnlyList<StatId> derived = ClassStatRelevance.ShownDerivedFrom(rules, primary, heroClass);
                // Связи есть, но классу ни одна не нужна: строка остаётся, чтобы игрок не гадал, куда делась основная.
                if (derived.Count == 0)
                {
                    parts.Add(string.Format(_primaryNoEffectFormat, ItemTextFormat.StatName(primary)));
                    continue;
                }
                string names = string.Join(", ", derived.Select(id => LowerFirst(ItemTextFormat.StatName(id))));
                parts.Add(string.Format(_primaryEffectFormat, ItemTextFormat.StatName(primary), names));
            }
        }
        _effectsHint.Text = string.Format(_effectsFormat, string.Join(_primaryEffectSeparator, parts));
        // Без профиля или без связей (правила без основных) подсказке нечего сказать.
        _hasEffects = parts.Count > 0;
        _effectsHint.Visible = _effectsHintEnabled && _hasEffects;
    }

    // «Урон ближнего боя» → «урон ближнего боя»: название внутри фразы. ToLowerInvariant знает и кириллицу.
    private static string LowerFirst(string text) =>
        text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    private void BuildPrimaryRows()
    {
        foreach (StatId primary in Primaries)
        {
            var row = _primaryRowScene.Instantiate<PrimaryStatRow>();
            row.Stat = (int)primary;
            _primaryBox.AddChild(row);
            // Строки — дети экрана: отписка не нужна.
            row.PlusClicked += OnPlusClicked;
            row.MinusClicked += OnMinusClicked;
            _primaryRows[primary] = row;
        }
    }

    // Строки производных, нужных классу героя; без профиля — все. Зовётся при входе в дерево и при каждом Setup
    // (в том числе после смены класса). Тот же набор в том же порядке не перестраивается.
    private void BuildDerivedRows()
    {
        HeroClassSpec? heroClass = _profile?.ClassSpec;
        StatId[] wanted = DerivedStats.Where(id => ClassStatRelevance.IsShown(id, heroClass)).ToArray();
        if (wanted.SequenceEqual(_derivedRows.Keys))
            return;

        foreach (StatRow old in _derivedRows.Values)
        {
            _derivedBox.RemoveChild(old);
            old.QueueFree();
        }
        _derivedRows.Clear();
        foreach (StatId derived in wanted)
        {
            var row = _statRowScene.Instantiate<StatRow>();
            _derivedBox.AddChild(row);
            _derivedRows[derived] = row;
        }
    }

    // Профиль живёт в Session дольше экрана: подписки Core снимаются в _ExitTree, иначе события профиля
    // вызывали бы удалённый экран.
    private void Subscribe()
    {
        if (_subscribed || _profile is null || _draft is null)
            return;

        HeroLevel level = _profile.HeroLevel;
        level.ExperienceChanged += Refresh;
        level.LeveledUp += OnLeveledUp;
        level.PointsChanged += Refresh;
        _profile.Stats.Changed += OnStatChanged;
        _profile.ClassChanged += OnClassChanged;
        _draft.Changed += Refresh;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || _profile is null || _draft is null)
            return;

        HeroLevel level = _profile.HeroLevel;
        level.ExperienceChanged -= Refresh;
        level.LeveledUp -= OnLeveledUp;
        level.PointsChanged -= Refresh;
        _profile.Stats.Changed -= OnStatChanged;
        _profile.ClassChanged -= OnClassChanged;
        _draft.Changed -= Refresh;
        _subscribed = false;
    }

    private void OnLeveledUp(int level) => Refresh();

    // Смена класса вернула все разложенные очки (DESIGN.md, 6.6): прежний черновик считался от другой раскладки,
    // поэтому он пересоздаётся пустым, как при новом профиле.
    private void OnClassChanged(HeroClass heroClass)
    {
        if (_profile is not null)
            Setup(_profile);
    }

    private void OnStatChanged(StatId stat) => Refresh();

    private void OnPlusClicked(int stat) => _draft?.TryAdd((StatId)stat);

    private void OnMinusClicked(int stat) => _draft?.TryRemove((StatId)stat);

    private void OnResetPressed() => DiscardDraft();

    private void OnApplyPressed()
    {
        if (_draft is null)
            return;

        int points = _draft.TotalPending;
        if (_draft.TryApply())
            EmitSignal(SignalName.AllocationApplied, points);
    }

    // Перерисовка целиком: событий немного, строк семнадцать, а одно место для всех случаев проще держать верным.
    private void Refresh()
    {
        if (!IsNodeReady() || _profile is null || _draft is null)
            return;

        HeroLevel level = _profile.HeroLevel;
        _levelLabel.Text = $"Уровень {level.Level}";
        _experienceBar.MaxValue = level.ExperienceToNext;
        _experienceBar.Value = level.Experience;
        _experienceLabel.Text = $"Опыт: {level.Experience} / {level.ExperienceToNext}";
        _pointsLabel.Text = $"Свободные очки: {_draft.Remaining}";

        StatBlock current = _profile.Stats;
        StatBlock preview = _draft.Preview();
        foreach ((StatId primary, PrimaryStatRow row) in _primaryRows)
        {
            (string text, Color? color) = ValueText(primary, current.Get(primary), preview.Get(primary));
            row.SetState(ItemTextFormat.StatName(primary), text, color, _draft.CanAdd(primary), _draft.CanRemove(primary));
        }

        foreach ((StatId derived, StatRow row) in _derivedRows)
        {
            (string text, Color? color) = ValueText(derived, current.Get(derived), preview.Get(derived));
            row.Set(ItemTextFormat.StatName(derived), text, color);
        }

        bool hasDraft = !_draft.IsEmpty;
        _applyButton.Disabled = !hasDraft;
        _resetButton.Disabled = !hasDraft;
        _draftLabel.Text = hasDraft
            ? $"Не применено очков: {_draft.TotalPending}"
            : "Нажимайте «+», чтобы разложить свободные очки.";
    }

    // «120» без черновика или когда число на экране не меняется; «120 → 150» цветом лучше или хуже — когда меняется.
    private (string Text, Color? Color) ValueText(StatId stat, float current, float preview)
    {
        string now = ItemTextFormat.StatTotal(stat, current);
        string next = ItemTextFormat.StatTotal(stat, preview);
        if (now == next)
            return (now, null);

        int sign = ItemTextFormat.StatBonusSign(stat, ModifierKind.Flat, preview - current);
        return ($"{now} → {next}", UiColors.Delta(this, sign));
    }
}
