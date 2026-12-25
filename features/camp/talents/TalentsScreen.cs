using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Progression;
using Game.Core.Talents;
using Game.Shared;
using Godot;

namespace Game.Camp;

/// <summary>
/// Вкладка лагеря «Таланты» (DESIGN.md, 6.7): постоянные очки талантов текущего класса. Колонка на каждую видимую
/// ветку, справа описание узла под мышью, сверху счётчики очков, «Сменить стихию» и «Сбросить».
/// <para>
/// Это презентер (CLAUDE.md, «Интерфейс»). Модель — раскладка класса <see cref="HeroProfile.Talents"/>; имена и
/// описания — из ресурсов классов (<see cref="HeroClassDef.Talents"/>). Вид — общее с панелью
/// захода дерево <see cref="TalentTreeView"/>. По его сигналам экран зовёт раскладку, по <see cref="TalentLoadout.Changed"/>
/// и <see cref="HeroLevel.LeveledUp"/> перерисовывает всё, по <see cref="HeroProfile.ClassChanged"/> берёт раскладку
/// и ветки нового класса. Класс без дерева видит заглушку.
/// </para>
/// <para>
/// Покупка действует сразу, черновика нет: сброс бесплатный. Пока ветка группы (стихия мага) не выбрана, на её месте
/// колонка выбора; «Сменить стихию» ставит её туда же снова.
/// </para>
/// <para>
/// Контракт для лагеря: модель приходит через <see cref="Setup"/>, <c>Session</c> экран не читает и не сохраняет:
/// после каждого изменения игрока шлёт <see cref="LoadoutChangedEventHandler"/>, и сохраняет игру корень лагеря.
/// </para>
/// </summary>
public partial class TalentsScreen : Control
{
    /// <summary>Игрок изменил раскладку: купил ранг, сбросил очки, выбрал или сменил стихию.</summary>
    [Signal]
    public delegate void LoadoutChangedEventHandler();

    [ExportGroup("Узлы")]
    /// <summary>Всё, кроме заглушки: скрыто у класса без дерева.</summary>
    [Export] private Control _content = null!;
    [Export] private Control _stub = null!;
    [Export] private Label _freeLabel = null!;
    [Export] private Label _spentLabel = null!;
    [Export] private Button _changeButton = null!;
    [Export] private Button _resetButton = null!;
    [Export] private TalentTreeView _view = null!;
    /// <summary>Пометка «пока не действуют в бою»: видна, пока в дереве есть узлы без эффекта.</summary>
    [Export] private Control _effectsNote = null!;

    // Тексты. Значения записаны в talents_screen.tscn; {0} — подстановка string.Format.
    [ExportGroup("Тексты")]
    [Export] private string _freeFormat = "";
    /// <summary>{0} — вложено очков, {1} — всего очков у героя.</summary>
    [Export] private string _spentFormat = "";
    [Export] private string _changeText = "";
    [Export] private string _keepText = "";

    private HeroProfile? _profile;
    private IReadOnlyList<HeroClassDef> _classes = [];

    // Раскладка и дерево текущего класса; null — у класса дерева нет.
    private TalentLoadout? _loadout;
    private TalentTreeDef? _tree;

    // Игрок нажал «Сменить стихию»: на месте выбранной ветки колонка выбора.
    private bool _changing;

    // Подписан ли экран на события модели: подписка живёт, пока экран в дереве (CLAUDE.md, «Имена», правило 7).
    private bool _subscribed;

    /// <summary>Есть ли у класса дерево (иначе видна заглушка). Для проверок скриптом.</summary>
    public bool HasTree => _content.Visible && !_stub.Visible;

    public string FreeText => _freeLabel.Text;

    public string SpentText => _spentLabel.Text;

    public Button ResetButton => _resetButton;

    /// <summary>«Сменить стихию», она же «Оставить»; скрыта, пока менять нечего. Для проверок скриптом.</summary>
    public Button ChangeButton => _changeButton;

    /// <summary>Дерево: колонки веток и описание узла. Для проверок скриптом.</summary>
    public TalentTreeView View => _view;

    /// <summary>
    /// Отдаёт экрану профиль героя и ресурсы классов (названия и описания узлов). Можно вызвать до входа в дерево
    /// и после; повторный вызов с другим профилем отписывается от старого.
    /// </summary>
    /// <exception cref="ArgumentNullException">Профиль или список классов равны <c>null</c>.</exception>
    public void Setup(HeroProfile profile, IReadOnlyList<HeroClassDef> classes)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(classes);
        Unsubscribe();
        _profile = profile;
        _classes = classes;
        TakeClass();
        if (IsInsideTree() && IsNodeReady())
        {
            Subscribe();
            Refresh();
        }
    }

    public override void _Ready()
    {
        // Кнопки — дети экрана и живут столько же: отписка не нужна.
        _changeButton.Pressed += OnChangePressed;
        _resetButton.Pressed += OnResetPressed;
        _view.NodePressed += OnNodePressed;
        _view.BranchPressed += OnBranchPressed;
        Subscribe();
        Refresh();
    }

    public override void _EnterTree()
    {
        // Первый вход: узлов ещё нет, подписку сделает _Ready. Повторный вход (экран убрали и вернули) — здесь.
        if (!IsNodeReady())
            return;
        // Пока экрана не было в дереве, класс могли сменить.
        TakeClass();
        Subscribe();
        // Дети войдут в дерево после этого вызова (CLAUDE.md, шаг 3): кнопки узлов берут цвета темы только в дереве.
        Callable.From(RefreshInTree).CallDeferred();
    }

    private void RefreshInTree()
    {
        if (IsInstanceValid(this) && IsInsideTree())
            Refresh();
    }

    public override void _ExitTree() => Unsubscribe();

    // Раскладка и описания текущего класса. Показанное описание и начатая смена стихии относились к прежнему.
    private void TakeClass()
    {
        _loadout = _profile?.Talents;
        _tree = _loadout is null ? null : _classes.FirstOrDefault(def => def?.Id == _profile!.Class)?.Talents;
        _changing = false;
        _view.Setup(_tree);
        _effectsNote.Visible = _tree?.HasNodesWithoutEffect ?? false;
    }

    // Профиль живёт в Session дольше экрана: подписки Core снимаются в _ExitTree, иначе события профиля
    // вызывали бы удалённый экран.
    private void Subscribe()
    {
        if (_subscribed || _profile is null)
            return;
        _profile.ClassChanged += OnClassChanged;
        _profile.HeroLevel.LeveledUp += OnLeveledUp;
        if (_loadout is not null)
            _loadout.Changed += Refresh;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || _profile is null)
            return;
        _profile.ClassChanged -= OnClassChanged;
        _profile.HeroLevel.LeveledUp -= OnLeveledUp;
        if (_loadout is not null)
            _loadout.Changed -= Refresh;
        _subscribed = false;
    }

    // Раскладка у каждого класса своя: подписка переезжает на новую.
    private void OnClassChanged(string heroClass)
    {
        Unsubscribe();
        TakeClass();
        Subscribe();
        Refresh();
    }

    private void OnLeveledUp(int level) => Refresh();

    // ---------- Действия игрока ----------

    private void OnNodePressed(string nodeId)
    {
        // Отказ ничего не меняет, причина уже в описании.
        if (_loadout?.TryBuy(nodeId) == TalentRefusal.None)
            EmitSignal(SignalName.LoadoutChanged);
    }

    private void OnResetPressed()
    {
        if (_loadout?.Reset() > 0)
            EmitSignal(SignalName.LoadoutChanged);
    }

    private void OnChangePressed()
    {
        _changing = !_changing;
        _view.ShowHint();
        Refresh();
    }

    private void OnBranchPressed(string branchId)
    {
        if (_loadout is null)
            return;
        bool same = _loadout.ChosenBranch == branchId;
        _changing = false;
        // Та же стихия — просто закрыть выбор: раскладка не меняется и события не шлёт.
        if (same)
        {
            Refresh();
            return;
        }

        _loadout.ChooseBranch(branchId);
        EmitSignal(SignalName.LoadoutChanged);
    }

    // ---------- Показ ----------

    private void Refresh()
    {
        bool hasTree = _loadout is not null && _tree is not null;
        _content.Visible = hasTree;
        _stub.Visible = !hasTree;
        _view.Display(_loadout, _changing);
        if (_loadout is null)
            return;

        _freeLabel.Text = string.Format(_freeFormat, _loadout.FreePoints);
        _spentLabel.Text = string.Format(_spentFormat, _loadout.SpentPoints, _loadout.TotalPoints);
        _resetButton.Disabled = _loadout.SpentPoints == 0;
        _changeButton.Visible = _loadout.ChosenBranch is not null;
        _changeButton.Text = _changing ? _keepText : _changeText;
    }
}
