using Game.Player;
using Game.Shared;
using Godot;

namespace Game.Hud;

/// <summary>
/// Подсказка управления в бою (DESIGN.md, 11, «Подсказки новичку»): движение, атака, приём класса на ПКМ, способности,
/// смена оружия, пауза — с текущими клавишами. Маленький элемент HUD, один скрипт без своего презентера
/// (CLAUDE.md, «Интерфейс», п. 6): когда её показывать, решает <see cref="HudRoot"/> по сигналам захода.
/// <para>
/// Видна с начала захода до волны 1 (выбор первой способности и перерыв) без отсчёта: <see cref="ShowBeforeFirstWave"/>.
/// С началом волны 1 — ещё <see cref="_waveShowTime"/> секунд, последние <see cref="_fadeTime"/> из них гаснет:
/// <see cref="StartCountdown"/>. Отсчёт за заход один: дальше подсказка скрыта до конца захода, даже если HUD
/// подключат к тому же заходу заново посреди волны 1; новый заход начинает <see cref="ResetForNewRun"/>. На паузе дерева отсчёт стоит (HUD работает и на
/// паузе, поэтому кадры пропускаются по <c>GetTree().Paused</c>). Сохранение не меняется: подсказка в каждом заходе.
/// </para>
/// <para>
/// Клавиши читаются из <see cref="InputMap"/> через <see cref="InputHints"/> при каждом показе и по
/// <see cref="RefreshKeys"/> (корень захода зовёт его после изменения настроек из паузы). Название приёма — из данных
/// приёма героя (<see cref="HeroMoveDef.Title"/>, со строчной: «блок щитом», «перекат», «барьер»); у героя без приёма
/// строки нет.
/// Тексты строк — шаблоны в controls_tip.tscn ({0}, {1} — клавиши и название приёма).
/// </para>
/// </summary>
public partial class ControlsTip : PanelContainer
{
    // Что сейчас показывает подсказка. Hidden — ничего (до захода, после отсчёта, с волны 2).
    private enum Phase { Hidden, BeforeFirstWave, Countdown }

    /// <summary>Сколько секунд подсказка видна с начала волны 1 (вместе с угасанием).</summary>
    [Export] private double _waveShowTime = 8.0;

    /// <summary>Сколько последних секунд показа подсказка гаснет.</summary>
    [Export] private double _fadeTime = 1.5;

    [ExportGroup("Узлы")]
    [Export] private Label _moveLabel = null!;
    [Export] private Label _attackLabel = null!;
    [Export] private Label _secondaryLabel = null!;
    [Export] private Label _swapLabel = null!;
    [Export] private Label _abilitiesLabel = null!;
    [Export] private Label _pauseLabel = null!;

    // Шаблоны строк из .tscn: код только подставляет клавиши, как HudRoot подставляет числа.
    private string _moveFormat = "";
    private string _attackFormat = "";
    private string _secondaryFormat = "";
    private string _swapFormat = "";
    private string _abilitiesFormat = "";
    private string _pauseFormat = "";

    private Hero? _hero;
    private Phase _phase = Phase.Hidden;
    private double _timeLeft;
    private bool _enabled = true;
    // Отсчёт волны 1 в этом заходе уже запускали: повторный StartCountdown ничего не делает.
    private bool _countdownUsed;

    /// <summary>
    /// Галочка «Подсказки управления» в настройках. Выключена — подсказка не видна, но фазы и отсчёт идут как обычно:
    /// включённая обратно посреди отсчёта, она покажет остаток. Ставит корень захода (Main).
    /// </summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (IsNodeReady())
                UpdateVisibility();
        }
    }

    /// <summary>Подсказка на экране (видна и не погасла). Для проверок скриптом.</summary>
    public bool IsShown => Visible && Modulate.A > 0f;

    /// <summary>Идёт отсчёт после начала волны 1. Для проверок скриптом.</summary>
    public bool IsCountingDown => _phase == Phase.Countdown;

    /// <summary>Сколько секунд показа осталось; вне отсчёта — 0. Для проверок скриптом.</summary>
    public double TimeLeft => _phase == Phase.Countdown ? _timeLeft : 0.0;

    /// <summary>Видимые строки через перевод строки. Для проверок скриптом.</summary>
    public string Text
    {
        get
        {
            var lines = new System.Collections.Generic.List<string>();
            foreach (Label label in Labels())
            {
                if (label.Visible)
                    lines.Add(label.Text);
            }
            return string.Join("\n", lines);
        }
    }

    /// <summary>Строка приёма на ПКМ; пусто — строки нет (у героя нет приёма). Для проверок скриптом.</summary>
    public string SecondaryText => _secondaryLabel.Visible ? _secondaryLabel.Text : "";

    /// <summary>Герой, чей приём на ПКМ называет подсказка. Можно звать до и после добавления в дерево.</summary>
    public void Setup(Hero hero)
    {
        _hero = hero;
        if (IsNodeReady())
            RefreshKeys();
    }

    public override void _Ready()
    {
        _moveFormat = _moveLabel.Text;
        _attackFormat = _attackLabel.Text;
        _secondaryFormat = _secondaryLabel.Text;
        _swapFormat = _swapLabel.Text;
        _abilitiesFormat = _abilitiesLabel.Text;
        _pauseFormat = _pauseLabel.Text;
        SetProcess(false);
        RefreshKeys();
        UpdateVisibility();
    }

    /// <summary>Показать без отсчёта: заход начался, волна 1 ещё впереди.</summary>
    public void ShowBeforeFirstWave()
    {
        SetPhase(Phase.BeforeFirstWave);
    }

    /// <summary>
    /// Началась волна 1: показать ещё <see cref="_waveShowTime"/> секунд. Отсчёт за заход запускается один раз:
    /// повторный вызов (HUD подключили к заходу заново посреди волны 1) ни идущий отсчёт не перезапускает,
    /// ни скрытую после него подсказку не показывает.
    /// </summary>
    public void StartCountdown()
    {
        if (_countdownUsed)
            return;
        _countdownUsed = true;
        _timeLeft = _waveShowTime;
        SetPhase(Phase.Countdown);
    }

    /// <summary>Скрыть до следующего <see cref="ShowBeforeFirstWave"/>: волна 2 и дальше, исход захода.</summary>
    public void HideTip() => SetPhase(Phase.Hidden);

    /// <summary>Другой заход: снова разрешить отсчёт волны 1 и скрыть подсказку. Зовёт HUD при подключении нового захода.</summary>
    public void ResetForNewRun()
    {
        _countdownUsed = false;
        SetPhase(Phase.Hidden);
    }

    /// <summary>Перечитывает клавиши и приём героя. Зовут HUD при показе и корень захода после изменения настроек.</summary>
    public void RefreshKeys()
    {
        if (!IsNodeReady())
            return;
        _moveLabel.Text = string.Format(_moveFormat, InputHints.MoveKeys());
        _attackLabel.Text = string.Format(_attackFormat, InputHints.KeyOf(InputActions.Attack));
        _swapLabel.Text = string.Format(_swapFormat, InputHints.KeyOf(InputActions.SwapWeapon));
        _abilitiesLabel.Text = string.Format(_abilitiesFormat,
            InputHints.KeyOf(InputActions.Ability1), InputHints.KeyOf(InputActions.Ability2));
        _pauseLabel.Text = string.Format(_pauseFormat, InputHints.KeyOf(InputActions.Pause));

        // Приём героя: у героя без приёма (или пока героя нет) ПКМ ничего не делает — строки нет.
        HeroMoveDef? move = _hero != null && IsInstanceValid(_hero) ? _hero.SecondaryMove : null;
        _secondaryLabel.Visible = move != null;
        if (move != null)
            _secondaryLabel.Text = string.Format(_secondaryFormat, InputHints.KeyOf(InputActions.Block), LowerFirst(move.Title));
    }

    public override void _Process(double delta)
    {
        // HUD работает и на паузе (process_mode Always): отсчёт стоит, пока дерево на паузе.
        if (GetTree().Paused)
            return;

        _timeLeft -= delta;
        if (_timeLeft <= 0.0)
        {
            SetPhase(Phase.Hidden);
            return;
        }
        UpdateFade();
    }

    private void SetPhase(Phase phase)
    {
        _phase = phase;
        // Клавиши могли смениться, пока подсказка была скрыта или видна: каждый показ — с текущими.
        if (phase != Phase.Hidden)
            RefreshKeys();
        SetProcess(phase == Phase.Countdown);
        UpdateFade();
        UpdateVisibility();
    }

    private void UpdateVisibility() => Visible = _enabled && _phase != Phase.Hidden;

    // Последние _fadeTime секунд отсчёта прозрачность падает до нуля; до отсчёта и в его начале — полная.
    private void UpdateFade()
    {
        float alpha = 1f;
        if (_phase == Phase.Countdown && _fadeTime > 0.0 && _timeLeft < _fadeTime)
            alpha = (float)Mathf.Clamp(_timeLeft / _fadeTime, 0.0, 1.0);
        Modulate = new Color(Modulate, alpha);
    }

    // Название приёма внутри строки: «Блок щитом» → «блок щитом». ToLowerInvariant знает и кириллицу.
    private static string LowerFirst(string text) =>
        text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    private Label[] Labels() =>
        new[] { _moveLabel, _attackLabel, _secondaryLabel, _swapLabel, _abilitiesLabel, _pauseLabel };
}
