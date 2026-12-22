using Game.Abilities;
using Game.Run;
using Godot;

namespace Game.Hud;

/// <summary>
/// Экран выбора способности в перерыве захода, его презентер (CLAUDE.md, «Интерфейс»). Модель — RunController:
/// по AbilityChoiceRequested экран показывает до трёх карточек (AbilityCard) из CurrentChoiceList, по Clicked карточки
/// зовёт ChooseAbility, а по AbilityChoicesFinished, RunWon и RunLost прячется. Счётчики «взято N из M» и название
/// применяемой, которую улучшает усиление, читает из RunController.Abilities. Фокус на первой карточке: стрелки и Tab двигают его, ui_accept выбирает, мышь — щелчок.
/// Затемнение под карточками ловит щелчки, поэтому в игру (_UnhandledInput героя) они не проходят.
/// </summary>
public partial class AbilityChoiceScreen : Control
{
    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    [Export] private RunController? _run;

    [Export] private Label _titleLabel = null!;

    /// <summary>Карточки по порядку; лишние (вариантов меньше трёх) скрываются.</summary>
    [Export] private Godot.Collections.Array<AbilityCard> _cards = new();

    /// <summary>Заголовок выбора применяемой.</summary>
    [Export] private string _activeTitle = "Выберите способность (Q/E)";

    /// <summary>Заголовок обычного выбора после волны.</summary>
    [Export] private string _regularTitle = "Выберите способность";

    // Заход, на чьи сигналы экран подписан сейчас. Отдельно от _run, как в HudRoot.
    private RunController? _bound;

    /// <summary>Карточка (0–2), для проверок скриптом.</summary>
    public AbilityCard GetCard(int index) => _cards[index];

    /// <summary>Сколько карточек видно сейчас. Для проверок скриптом.</summary>
    public int VisibleCardCount
    {
        get
        {
            int count = 0;
            foreach (AbilityCard card in _cards)
            {
                if (card.Visible)
                    count++;
            }
            return count;
        }
    }

    /// <summary>Заголовок сейчас. Для проверок скриптом.</summary>
    public string Title => _titleLabel.Text;

    /// <summary>Подключает заход. Можно звать до и после добавления в дерево; экран сам прочитает, идёт ли выбор.</summary>
    public void Setup(RunController run)
    {
        _run = run;
        if (IsNodeReady() && IsInsideTree())
            Bind(run);
    }

    public override void _Ready()
    {
        Visible = false;
        // Карточки — дочерние узлы экрана и живут столько же: отписка не нужна.
        foreach (AbilityCard card in _cards)
            card.Clicked += OnCardClicked;
        if (_run != null)
            Bind(_run);
    }

    public override void _EnterTree()
    {
        if (IsNodeReady() && _run != null)
            Bind(_run);
    }

    public override void _ExitTree()
    {
        // Экран может жить меньше захода: подписка += хранится в заходе.
        Unbind();
    }

    private void Bind(RunController run)
    {
        Unbind();
        _bound = run;
        _bound.AbilityChoiceRequested += OnChoiceRequested;
        _bound.AbilityChoicesFinished += Close;
        _bound.RunWon += Close;
        _bound.RunLost += Close;

        // Подключение посреди выбора: показываем текущий.
        if (run.State == RunState.Intermission && run.IsChoosingAbility)
            OnChoiceRequested((int)run.ChoiceKind);
        else
            Close();
    }

    private void Unbind()
    {
        if (_bound != null && IsInstanceValid(_bound))
        {
            _bound.AbilityChoiceRequested -= OnChoiceRequested;
            _bound.AbilityChoicesFinished -= Close;
            _bound.RunWon -= Close;
            _bound.RunLost -= Close;
        }
        _bound = null;
    }

    private void OnChoiceRequested(int kind)
    {
        if (_bound == null)
            return;

        _titleLabel.Text = (AbilityChoiceKind)kind == AbilityChoiceKind.Active ? _activeTitle : _regularTitle;

        var choice = _bound.CurrentChoiceList;
        RunAbilitiesController? abilities = _bound.Abilities;
        for (int i = 0; i < _cards.Count; i++)
        {
            AbilityCard card = _cards[i];
            card.Visible = i < choice.Count;
            if (i < choice.Count)
            {
                AbilityDef def = choice[i];
                // У усиления карточка показывает, чью применяемую оно улучшает: название берём из набора захода.
                string? target = string.IsNullOrEmpty(def.Upgrades) ? null : abilities?.GetDef(def.Upgrades)?.DisplayName;
                card.Display(def, abilities?.TimesTaken(def.Id) ?? 0, target);
            }
        }

        Visible = true;
        if (_cards.Count > 0 && choice.Count > 0)
            Focus(_cards[0]);
    }

    private void Close()
    {
        Visible = false;
    }

    private void OnCardClicked(string id)
    {
        // Экран не решает, что дальше: следующий выбор или конец очереди придут сигналом захода.
        if (_bound != null && IsInstanceValid(_bound))
            _bound.ChooseAbility(id);
    }

    private static void Focus(Control control)
    {
        // Фокус можно дать только узлу в дереве и видимому: иначе откладываем до конца кадра (как в HudRoot).
        if (control.IsInsideTree() && control.IsVisibleInTree())
            control.GrabFocus();
        else
            control.CallDeferred(Control.MethodName.GrabFocus);
    }
}
