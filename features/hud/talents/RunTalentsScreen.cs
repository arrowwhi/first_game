using Game.Core.Talents;
using Game.Run;
using Game.Shared;
using Godot;

namespace Game.Hud;

/// <summary>
/// Таланты в заходе (DESIGN.md, 6.7): кнопка «Таланты (N)», панель дерева на весь экран и сообщение о новом временном
/// очке. Корень щелчков не ловит и виден всегда, показываются и прячутся его части.
/// <para>
/// Это презентер (CLAUDE.md, «Интерфейс»). Модель — заход: ранги и очки <see cref="RunController.Talents"/>, а меняет
/// их только методами <see cref="RunController.TryBuyTalent"/> и <see cref="RunController.ChooseTalentBranch"/>. Вид —
/// общее с вкладкой лагеря дерево <see cref="TalentTreeView"/>. Сброса и смены стихии здесь нет: это дело лагеря.
/// </para>
/// <para>
/// Когда можно открыть: в перерыве после выбора способности (<see cref="RunController.CanSpendTalents"/>), в бесконечном
/// режиме — пока герой не шагнул в дверь. Кнопка видна, если есть свободное очко. Открытая панель не закрывается сама,
/// когда очки кончились, но закрывается, как только тратить стало нельзя: началась волна, экран темнеет перед сменой
/// комнаты, заход кончился. Мир под панелью идёт, как под выбором способности; щелчки до него не доходят.
/// </para>
/// </summary>
public partial class RunTalentsScreen : Control
{
    /// <summary>Панель закрыта (игроком или потому, что перерыв кончился). HUD возвращает фокус своей кнопке.</summary>
    [Signal]
    public delegate void ClosedEventHandler();

    [ExportGroup("Узлы")]
    [Export] private Button _openButton = null!;
    [Export] private LootToast _toast = null!;
    /// <summary>Панель целиком, с затемнением под ней.</summary>
    [Export] private Control _window = null!;
    [Export] private Label _freeLabel = null!;
    [Export] private Label _progressLabel = null!;
    [Export] private Button _closeButton = null!;
    [Export] private TalentTreeView _view = null!;
    /// <summary>Пометка «пока не действуют в бою»: видна, пока в дереве есть узлы без эффекта.</summary>
    [Export] private Control _effectsNote = null!;

    // Тексты. Значения записаны в run_talents_screen.tscn.
    [ExportGroup("Тексты")]
    /// <summary>{0} — свободные временные очки.</summary>
    [Export] private string _openFormat = "";
    [Export] private string _freeFormat = "";
    /// <summary>{0} — вложено за заход, {1} — всего дал заход, {2} — опыт к следующему очку, {3} — сколько его нужно.</summary>
    [Export] private string _progressFormat = "";

    private RunController? _run;
    private RoomFlowController? _flow;
    private TalentTreeDef? _tree;

    // Модели, на которые экран подписан сейчас; подписка живёт, пока экран в дереве (как в HudRoot).
    private RunController? _boundRun;
    private RoomFlowController? _boundFlow;
    private RunTalents? _boundTalents;

    /// <summary>Открыта ли панель. Для проверок скриптом, как и остальные свойства ниже.</summary>
    public bool IsOpen => _window.Visible;

    public Button OpenButton => _openButton;

    public Button CloseButton => _closeButton;

    public LootToast Toast => _toast;

    public TalentTreeView View => _view;

    public string FreeText => _freeLabel.Text;

    public string ProgressText => _progressLabel.Text;

    /// <summary>Можно ли сейчас открыть панель (кнопка при этом видна, только если есть свободное очко).</summary>
    public bool CanOpen => _boundTalents != null && _tree != null && IsInstanceValid(_boundRun) && _boundRun!.CanSpendTalents
        && !(_boundFlow != null && IsInstanceValid(_boundFlow) && _boundFlow.IsTransitioning);

    /// <summary>Подключает заход; его таланты уже настроены (<see cref="RunController.SetupTalents"/>).</summary>
    public void SetupRun(RunController run)
    {
        _run = run;
        Rebind();
    }

    /// <summary>Подключает поток комнат: по нему панель закрывается, когда герой уходит через дверь.</summary>
    public void SetupRooms(RoomFlowController flow)
    {
        _flow = flow;
        Rebind();
    }

    /// <summary>Ресурс дерева класса: названия и описания узлов; <c>null</c> — дерева нет.</summary>
    public void SetupTree(TalentTreeDef? tree)
    {
        _tree = tree;
        _view.Setup(tree);
        _effectsNote.Visible = tree?.HasNodesWithoutEffect ?? false;
        Refresh();
    }

    public override void _Ready()
    {
        _window.Visible = false;
        _openButton.Visible = false;
        // Кнопки и дерево — дети экрана и живут столько же: отписка не нужна.
        _openButton.Pressed += () => Open();
        _closeButton.Pressed += () => Close();
        _view.NodePressed += OnNodePressed;
        _view.BranchPressed += OnBranchPressed;
        Rebind();
    }

    public override void _EnterTree()
    {
        // Повторный вход: дети войдут в дерево после этого вызова, а дерево талантов берёт цвета темы только в нём.
        if (IsNodeReady())
            Callable.From(Rebind).CallDeferred();
    }

    public override void _ExitTree() => Unbind();

    // Esc закрывает панель раньше, чем откроет паузу: _Input приходит до _UnhandledInput меню паузы. Под открытой
    // паузой Esc принадлежит ей.
    public override void _Input(InputEvent @event)
    {
        if (!IsOpen || GetTree().Paused)
            return;
        if (!@event.IsActionPressed(InputActions.Pause) && !@event.IsActionPressed(InputActions.UiCancel))
            return;
        GetViewport().SetInputAsHandled();
        Close();
    }

    /// <summary>Открывает панель. <c>false</c> — уже открыта или сейчас нельзя (<see cref="CanOpen"/>).</summary>
    public bool Open()
    {
        if (IsOpen || !CanOpen)
            return false;
        _view.ShowHint();
        _window.Visible = true;
        Refresh();
        // Фокус у «Готово»: иначе Enter нажал бы «Дальше» под панелью и начал волну.
        _closeButton.GrabFocus();
        return true;
    }

    /// <summary>Закрывает панель. <c>false</c> — не была открыта.</summary>
    public bool Close()
    {
        if (!IsOpen)
            return false;
        _window.Visible = false;
        _closeButton.ReleaseFocus();
        EmitSignal(SignalName.Closed);
        return true;
    }

    // ---------- Подписки ----------

    private void Rebind()
    {
        // Отложенный вызов из _EnterTree мог прийти к уже удалённому экрану.
        if (!IsInstanceValid(this) || !IsNodeReady() || !IsInsideTree())
            return;
        Unbind();
        if (_run != null && IsInstanceValid(_run))
        {
            _boundRun = _run;
            _boundRun.IntermissionStarted += OnWaveBoundary;
            _boundRun.WaveStarted += OnWaveBoundary;
            _boundRun.AbilityChoicesFinished += Refresh;
            _boundRun.RunWon += Refresh;
            _boundRun.RunLost += Refresh;
            // Таланты — обычный объект C#, его держит заход: события C#, а не сигналы.
            _boundTalents = _boundRun.Talents;
            if (_boundTalents != null)
            {
                _boundTalents.PointsGained += OnPointsGained;
                _boundTalents.Changed += Refresh;
            }
        }

        if (_flow != null && IsInstanceValid(_flow))
        {
            _boundFlow = _flow;
            _boundFlow.FadeRequested += OnFadeRequested;
        }

        Refresh();
    }

    private void Unbind()
    {
        if (_boundRun != null && IsInstanceValid(_boundRun))
        {
            _boundRun.IntermissionStarted -= OnWaveBoundary;
            _boundRun.WaveStarted -= OnWaveBoundary;
            _boundRun.AbilityChoicesFinished -= Refresh;
            _boundRun.RunWon -= Refresh;
            _boundRun.RunLost -= Refresh;
        }

        if (_boundTalents != null)
        {
            _boundTalents.PointsGained -= OnPointsGained;
            _boundTalents.Changed -= Refresh;
        }

        if (_boundFlow != null && IsInstanceValid(_boundFlow))
            _boundFlow.FadeRequested -= OnFadeRequested;

        _boundRun = null;
        _boundTalents = null;
        _boundFlow = null;
    }

    private void OnWaveBoundary(int wave, int totalWaves) => Refresh();

    // Снятие затемнения перерыва не меняет: волна новой комнаты начнётся в том же кадре.
    private void OnFadeRequested(bool toBlack, float seconds)
    {
        if (toBlack)
            Refresh();
    }

    private void OnPointsGained(int gained)
    {
        _toast.ShowTalentPoints(gained, _boundTalents!.FreePoints);
        Refresh();
    }

    // ---------- Действия игрока ----------

    // Отказ ничего не меняет: причина уже в описании дерева. Успех вернётся событием Changed и перерисует панель.
    private void OnNodePressed(string nodeId)
    {
        if (_boundRun != null && IsInstanceValid(_boundRun))
            _boundRun.TryBuyTalent(nodeId);
    }

    private void OnBranchPressed(string branchId)
    {
        if (_boundRun != null && IsInstanceValid(_boundRun))
            _boundRun.ChooseTalentBranch(branchId);
    }

    // ---------- Показ ----------

    private void Refresh()
    {
        if (!IsNodeReady())
            return;
        bool canOpen = CanOpen;
        if (!canOpen)
            Close();
        int free = _boundTalents?.FreePoints ?? 0;
        _openButton.Visible = canOpen && free > 0;
        _openButton.Text = string.Format(_openFormat, free);
        if (!IsOpen || _boundTalents is not { } talents)
            return;

        _freeLabel.Text = string.Format(_freeFormat, free);
        _progressLabel.Text = string.Format(_progressFormat, talents.SpentPoints, talents.TotalPoints,
            talents.ExperienceIntoPoint, talents.Tree.RunExperiencePerPoint);
        _view.Display(talents);
    }
}
