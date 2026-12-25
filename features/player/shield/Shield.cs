using System;
using Game.Core.Combat;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Player;

/// <summary>
/// Щит героя: держит состояние Core (<see cref="ShieldState"/>), гонит его время и перехватывает удары по зоне
/// получения урона героя (<see cref="IHitGuard"/>). Удар идёт в щит, если щит поднят, не пробит, доступен
/// и источник в секторе перед героем. Максимальная прочность — характеристика ShieldDurability владельца.
/// Надет ли щит, задаёт <see cref="ShieldDef"/>: без него (<see cref="SetDef"/> с null) щита нет — ПКМ ничего не делает.
/// Щит работает, только если блок щитом — приём класса героя (<see cref="ClassAllows"/>, шаг 13).
/// Узел стоит дочерним у героя в его начале координат: «вперёд» щита — локальная −Z, как у героя.
/// Когда поднимать и опускать, решает герой; щит только отказывает, если поднять нельзя.
/// </summary>
// Класс наследует узел и реализует интерфейс: как в C++ наследование от базового класса
// плюс от абстрактного класса с чисто виртуальными методами.
public partial class Shield : Node3D, IHitGuard
{
    /// <summary>Изменилась прочность или её максимум.</summary>
    [Signal] public delegate void DurabilityChangedEventHandler(float current, float max);

    /// <summary>Щит пробит (true) или пробитие кончилось (false).</summary>
    [Signal] public delegate void BrokenChangedEventHandler(bool broken);

    /// <summary>Щит поднят (true) или опущен (false).</summary>
    [Signal] public delegate void RaisedChangedEventHandler(bool raised);

    /// <summary>Щит стал доступен (надет и оружие ближнего боя в руках) или недоступен.</summary>
    [Signal] public delegate void AvailableChangedEventHandler(bool available);

    /// <summary>
    /// Щит принял удар: сколько поглощено (больше 0), откуда удар, характеристики атакующего (null — неизвестен)
    /// и тип его оружия числом WeaponType (0 — неизвестен). Источник события «при блоке» для способностей (шаг 8).
    /// Неблокируемый удар (удар по площади) до щита не доходит и сигнала не даёт.
    /// </summary>
    // Тип оружия числом, а не WeaponType?: аргумент сигнала должен быть типом движка, а «может не быть» им не является.
    [Signal] public delegate void BlockedEventHandler(float absorbed, Vector3 sourcePosition, StatsComponent? attacker, int weaponType);

    /// <summary>
    /// Числа щита. Пусто — щит не надет: не поднимается и не перехватывает удары. В заходе его задаёт
    /// связка с профилем через <see cref="SetDef"/> (ShieldDef надетого щита-предмета).
    /// </summary>
    [Export] private ShieldDef? _def;

    /// <summary>
    /// Модель щита в руке героя. Видна, пока щит доступен. Можно не задавать. У героя её задаёт сам герой из своей
    /// модели (<see cref="SetModel"/>, меш <c>HeroModel.ShieldModel</c>).
    /// </summary>
    [Export] private Node3D? _model;

    private ShieldState? _state;
    private StatsComponent? _stats;
    // Разрешает ли щит оружие в руках (ближнего боя). Вместе с надетым щитом даёт Available.
    private bool _weaponAllows = true;

    // Блок щитом — приём героя на ПКМ (у воина). Задаёт герой по приёму класса (Hero.SetupMove).
    private bool _classAllows = true;

    /// <summary>Текущая прочность. До Setup — 0.</summary>
    public float Durability => _state?.Durability ?? 0f;

    /// <summary>Максимальная прочность: характеристика ShieldDurability владельца. До Setup — 0.</summary>
    public float MaxDurability => _state?.MaxDurability ?? 0f;

    public bool IsRaised => _state?.IsRaised ?? false;

    public bool IsBroken => _state?.IsBroken ?? false;

    /// <summary>Сколько секунд ещё длится пробитие; 0, если щит не пробит.</summary>
    public float BrokenTimeLeft => _state?.BrokenTimeLeft ?? 0f;

    /// <summary>Во сколько раз меняется скорость бега владельца с поднятым щитом. Без ShieldDef — 1.</summary>
    public float MoveSpeedFactor => _def?.MoveSpeedFactor ?? 1f;

    /// <summary>Надет ли щит: задан <see cref="ShieldDef"/>.</summary>
    public bool IsEquipped => _def != null;

    /// <summary>
    /// Разрешает ли щит оружие в руках: у героя — только оружие ближнего боя. Задаёт герой при смене оружия.
    /// </summary>
    public bool WeaponAllows
    {
        get => _weaponAllows;
        set
        {
            bool was = Available;
            _weaponAllows = value;
            OnAvailabilityChanged(was);
        }
    }

    /// <summary>
    /// Разрешает ли щит класс героя: блок щитом — его приём на ПКМ (<see cref="ShieldBlockMoveDef"/>). Задаёт герой
    /// при смене приёма (Hero.SetupMove). По умолчанию да: герой без приёма из профиля (тестовые сцены) блокирует, как раньше.
    /// </summary>
    public bool ClassAllows
    {
        get => _classAllows;
        set
        {
            bool was = Available;
            _classAllows = value;
            OnAvailabilityChanged(was);
        }
    }

    /// <summary>
    /// Доступен ли щит: надет (<see cref="IsEquipped"/>), оружие в руках его разрешает (<see cref="WeaponAllows"/>)
    /// и блок щитом — приём класса (<see cref="ClassAllows"/>).
    /// Недоступный щит опускается, не поднимается, ударов не перехватывает и не виден в руке.
    /// Прочность и пробитие при этом идут как обычно.
    /// </summary>
    public bool Available => _weaponAllows && _classAllows && IsEquipped;

    public override void _Ready()
    {
        UpdateModel();
        // Время щита идёт только после Setup.
        SetPhysicsProcess(_state != null);
    }

    /// <summary>
    /// Подключает характеристики владельца и, если щит надет, создаёт полный щит с максимумом ShieldDurability.
    /// Звать после StatsComponent.Setup: до него блок характеристик нейтральный. Повторный вызов — ошибка в журнале.
    /// </summary>
    public void Setup(StatsComponent stats)
    {
        if (_stats != null)
        {
            GD.PushError($"{Name}: Setup уже вызван, повторный вызов пропущен.");
            return;
        }

        _stats = stats;
        // Блок характеристик — компонент-сосед, живёт столько же, сколько герой: отписка не нужна.
        stats.Block.Changed += OnStatChanged;
        if (_def != null)
            CreateState(_def);
    }

    /// <summary>
    /// Надевает щит с этими числами или снимает его (null): без щита блока нет. Тот же ShieldDef — ничего не делает.
    /// Другой ShieldDef — новое состояние: щит полный, опущен, не пробит. Можно звать и до <see cref="Setup"/>.
    /// </summary>
    public void SetDef(ShieldDef? def)
    {
        if (def == _def)
            return;

        bool was = Available;
        _def = def;
        if (_stats != null)
        {
            if (def != null)
                CreateState(def);
            else
                DropState();
        }
        OnAvailabilityChanged(was);
    }

    /// <summary>
    /// Поднимает щит. Отказ (false), если щит недоступен, пробит, не настроен или без прочности.
    /// Уже поднятый остаётся поднятым, это не отказ.
    /// </summary>
    public bool Raise()
    {
        if (_state == null || !Available)
            return false;
        return _state.Raise();
    }

    /// <summary>Опускает щит. Опущенный — ничего не делает.</summary>
    public void Lower()
    {
        _state?.Lower();
    }

    /// <summary>Полная прочность, не пробит, опущен: оживление и перезапуск владельца.</summary>
    public void Reset()
    {
        _state?.Reset();
    }

    /// <summary>
    /// Возвращает прочность сразу (талант «Кровавый щит»), не выше максимума. Пробитый и не надетый щит не чинит.
    /// Возвращает, сколько прочности вернулось на деле.
    /// </summary>
    public float RestoreDurability(float amount) => amount > 0f ? _state?.Restore(amount) ?? 0f : 0f;

    /// <summary>
    /// Перехват удара для HurtboxComponent: поднятый, не пробитый, доступный щит принимает удар из сектора спереди.
    /// Урон сверх остатка прочности проходит в здоровье (черновик, см. ShieldState.Absorb).
    /// </summary>
    public float Filter(float damage, Vector3 sourcePosition) => FilterHit(damage, new HitSource(sourcePosition));

    /// <summary>
    /// То же, что <see cref="Filter"/>, с полным источником удара (его передаёт HurtboxComponent.TakeHitFrom).
    /// Если щит что-то поглотил — сигнал <see cref="Blocked"/> с атакующим из источника.
    /// </summary>
    public float FilterHit(float damage, in HitSource source)
    {
        if (_state == null || !Available || !_state.IsRaised || _state.IsBroken)
            return damage;

        Vector3 facing = -GlobalBasis.Z;
        Vector3 toSource = source.Position - GlobalPosition;
        if (!_state.Rules.CanBlockFrom(facing.X, facing.Z, toSource.X, toSource.Z))
            return damage;

        float passed = _state.Absorb(damage);
        float absorbed = damage - passed;
        if (absorbed > 0f)
        {
            // Атакующего могли удалить, пока его стрела летела: удалённый объект в сигнал движка не передать
            // (упаковка в Variant бросит исключение), такой атакующий — «неизвестен».
            StatsComponent? attacker = source.Attacker != null && IsInstanceValid(source.Attacker) ? source.Attacker : null;
            EmitSignalBlocked(absorbed, source.Position, attacker, source.WeaponType is { } type ? (int)type : 0);
        }
        return passed;
    }

    public override void _PhysicsProcess(double delta)
    {
        _state?.Tick((float)delta);
    }

    // Новое состояние из чисел ShieldDef вместо прежнего. Прежнее опускается и отписывается.
    private void CreateState(ShieldDef def)
    {
        ShieldRules rules;
        try
        {
            rules = def.ToSpec();
        }
        // catch по типу исключения — как catch (const std::out_of_range&) в C++.
        catch (ArgumentOutOfRangeException e)
        {
            GD.PushError($"{Name}: неверные числа в {def.Id}: {e.Message}. Щит не работает.");
            DropState();
            return;
        }

        DropState();
        _state = new ShieldState(rules, ReadMaxDurability());
        // Группы методов, а не лямбды: от них можно отписаться (-=), когда состояние заменят.
        _state.DurabilityChanged += OnStateDurabilityChanged;
        _state.RaisedChanged += OnStateRaisedChanged;
        _state.Broken += OnStateBroken;
        _state.Recovered += OnStateRecovered;

        if (IsNodeReady())
            SetPhysicsProcess(true);
        EmitSignalDurabilityChanged(Durability, MaxDurability);
    }

    // Убирает состояние: опущенный, не пробитый щит без прочности.
    private void DropState()
    {
        if (_state == null)
            return;

        bool wasBroken = _state.IsBroken;
        _state.Lower();
        _state.DurabilityChanged -= OnStateDurabilityChanged;
        _state.RaisedChanged -= OnStateRaisedChanged;
        _state.Broken -= OnStateBroken;
        _state.Recovered -= OnStateRecovered;
        _state = null;

        if (IsNodeReady())
            SetPhysicsProcess(false);
        if (wasBroken)
            EmitSignalBrokenChanged(false);
        EmitSignalDurabilityChanged(0f, 0f);
    }

    /// <summary>
    /// Меняет меш щита в руке (у героя — при смене модели, Hero.SetupModel): прежний скрывается, новый виден, пока
    /// щит доступен. null — щит в руке не показывается. Состояние щита (прочность, поднят, пробит) не меняется.
    /// </summary>
    public void SetModel(Node3D? model)
    {
        if (_model != null && _model != model && IsInstanceValid(_model))
            _model.Visible = false;
        _model = model;
        UpdateModel();
    }

    private void OnStateDurabilityChanged(float current, float max) => EmitSignalDurabilityChanged(current, max);

    private void OnStateRaisedChanged(bool raised) => EmitSignalRaisedChanged(raised);

    private void OnStateBroken() => EmitSignalBrokenChanged(true);

    private void OnStateRecovered() => EmitSignalBrokenChanged(false);

    // Общий хвост WeaponAllows и SetDef: недоступный щит опускается, модель и сигнал — по итогу.
    private void OnAvailabilityChanged(bool was)
    {
        bool now = Available;
        if (!now)
            Lower();
        UpdateModel();
        if (now != was)
            EmitSignalAvailableChanged(now);
    }

    private void OnStatChanged(StatId id)
    {
        if (id == StatId.ShieldDurability)
            _state?.SetMaxDurability(ReadMaxDurability());
    }

    // Отрицательная характеристика (модификатор −100%) даёт щит без прочности, а не ошибку.
    private float ReadMaxDurability()
    {
        float value = _stats?.Block.Get(StatId.ShieldDurability) ?? 0f;
        return float.IsFinite(value) ? Mathf.Max(value, 0f) : 0f;
    }

    private void UpdateModel()
    {
        if (_model != null)
            _model.Visible = Available;
    }
}
