using System;
using System.Collections.Generic;
using Game.Core.Abilities;
using Game.Core.Combat;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Способности одного захода: владеет <see cref="RunAbilities"/> (что взято и что в слотах Q и E), строит предложения
/// по набору <see cref="AbilityPoolDef"/>, держит эффекты взятых способностей (<see cref="AbilityEffect"/>) и по Q/E
/// применяет способность слота (мана, перезарядка). Узел в run.tscn, дочерний RunController; RunController зовёт
/// <see cref="Setup"/> до старта захода. Новый заход — перезагрузка сцены: всё состояние создаётся заново.
/// </summary>
/// <remarks>
/// <para>
/// Общая схема (docs: «Схема способностей»): что делает способность, знает её эффект, а не контроллер. При первом
/// взятии контроллер просит у ресурса эффект (<see cref="AbilityDef.CreateEffect"/>), отдаёт ему контекст захода
/// (<see cref="AbilityContext"/>) и хранит по Id; на каждое взятие зовёт <see cref="AbilityEffect.Take"/>.
/// Эффекты подключены (<see cref="AbilityEffect.Attach"/>), пока контроллер в дереве: выход из дерева их отключает
/// (отписки, снятие модификаторов), повторный вход подключает снова. Ветвлений по типу ресурса нет.
/// </para>
/// <para>
/// Применяемая — <see cref="ActiveAbilityEffect"/>: общие проверки, мана и перезарядка здесь, «что сделать» — в эффекте.
/// </para>
/// <para>
/// Слоты в открытых методах — числа 0 (Q) и 1 (E), чтобы их видел GDScript; в Core это <see cref="ActiveSlot"/>.
/// Ввод Q/E читается в _UnhandledInput: клавиша, забранная интерфейсом, способность не применяет.
/// </para>
/// <para>
/// События оружия и щита героя для способностей оружия (<see cref="RunCombatEvents.WeaponHit"/>,
/// <see cref="RunCombatEvents.ProjectileLaunched"/>, <see cref="RunCombatEvents.StrikePlaced"/>,
/// <see cref="RunCombatEvents.Blocked"/>) поднимает этот контроллер: он подписан на сигналы оружия в слотах героя
/// и его щита, пока сам в дереве, и переподписывается по Hero.WeaponsChanged. RunController этих сигналов не знает.
/// </para>
/// </remarks>
public partial class RunAbilitiesController : Node
{
    /// <summary>Способность взята: её Id и сколько раз она теперь взята. Эффект к этому моменту уже применён.</summary>
    [Signal] public delegate void AbilityTakenEventHandler(string id, int times);

    /// <summary>Применяемая встала в слот: 0 — Q, 1 — E. Приходит после AbilityTaken.</summary>
    [Signal] public delegate void ActiveSlotFilledEventHandler(int slot, string id);

    /// <summary>Способность слота применена: мана потрачена, перезарядка пошла.</summary>
    [Signal] public delegate void ActiveUsedEventHandler(int slot, string id);

    /// <summary>Сколько слотов применяемых: Q и E.</summary>
    public const int SlotCount = 2;

    // Допуск сравнения времени, с: остаток перезарядки копится вычитанием float-шагов delta (как у оружия).
    private const float CooldownEpsilon = 1e-4f;

    /// <summary>Набор способностей захода.</summary>
    [Export] private AbilityPoolDef? _pool;

    private Hero? _hero;
    private Random _rng = new();
    private AbilityPool? _poolSpec;

    // Единственное состояние способностей захода: что взято и что в слотах.
    private readonly RunAbilities _run = new();

    // Ресурсы набора по Id: Core отдаёт AbilitySpec, а эффекту и интерфейсу нужен ресурс с числами.
    // Dictionary — хеш-таблица, как std::unordered_map.
    private readonly Dictionary<string, AbilityDef> _defs = new();

    // Эффекты взятых способностей по Id, в порядке первого взятия. Способность без эффекта (CreateEffect вернул null)
    // сюда не попадает. List рядом со словарём — чтобы подключать и отключать в одном и том же порядке.
    private readonly Dictionary<string, AbilityEffect> _effects = new();
    private readonly List<AbilityEffect> _effectOrder = new();

    // Контекст захода для эффектов: создаётся в Setup.
    private AbilityContext? _context;

    // Перезарядка слотов, с: сколько осталось и сколько было всего (для доли на значке).
    private readonly float[] _cooldownLeft = new float[SlotCount];
    private readonly float[] _cooldownTotal = new float[SlotCount];

    // События боя захода: сюда контроллер пересылает сигналы оружия и щита героя.
    private RunCombatEvents? _events;

    // Подписки на сигналы оружия героя: по оружию — его обработчики, чтобы снять ровно их (-= тем же делегатом).
    private readonly Dictionary<Weapon, WeaponHooks> _weaponHooks = new();
    private bool _heroConnected;

    // Обработчики сигналов одного оружия. record — класс с конструктором и свойствами из скобок.
    private sealed record WeaponHooks(
        Weapon.HitLandedEventHandler Hit,
        Weapon.ProjectileSpawnedEventHandler Spawned,
        MagicWeapon.StrikePlacedEventHandler? Strike);

    /// <summary>
    /// Можно ли применять способности по Q/E. RunController снимает флаг, когда заход окончен (победа или поражение).
    /// Взятие способностей флаг не трогает.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Setup прошёл: есть герой и набор.</summary>
    public bool IsSetUp => _hero != null && _poolSpec != null;

    /// <summary>Набор способностей захода (ресурс). null — не задан.</summary>
    public AbilityPoolDef? Pool => _pool;

    /// <summary>
    /// Подключает героя, события боя захода и генератор предложений. Звать один раз, до старта захода.
    /// Ошибка данных набора (повтор Id, неверный вид) — ошибка в журнале, способности не работают.
    /// </summary>
    // Random — System.Random с зерном (CLAUDE.md, «Слои и сборки», п. 6): его создаёт и передаёт заход.
    public void Setup(Hero hero, RunCombatEvents events, Random rng)
    {
        if (IsSetUp)
        {
            GD.PushError($"{Name}: Setup уже вызван, повторный вызов пропущен.");
            return;
        }
        if (_pool == null)
        {
            GD.PushError($"{Name}: не задан набор способностей (_pool), способностей в заходе не будет.");
            return;
        }

        try
        {
            _poolSpec = _pool.ToPool();
        }
        catch (ArgumentException e)
        {
            // ArgumentException — общий предок ошибок данных Core (в C++ — catch по базовому классу исключения).
            GD.PushError($"{Name}: набор {_pool.Id} с ошибкой: {e.Message}");
            return;
        }

        foreach (AbilityDef def in _pool.Abilities)
        {
            if (def == null)
                continue;
            _defs[def.Id] = def;
            if (def.DataError is { } error)
                GD.PushError($"{Name}: в наборе {_pool.Id} способность {def.Id} с ошибкой данных: {error}");
        }

        _hero = hero;
        _rng = rng;
        _events = events;
        // Поиск эффекта по Id — тот же GetEffect: усиление находит эффект своей применяемой, не зная контроллера.
        _context = new AbilityContext(hero, events, rng, this, GetEffect);
        if (IsInsideTree())
            ConnectHero();
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: эффекты отключены в _ExitTree, подключаем снова. При первом входе эффектов ещё нет.
        foreach (AbilityEffect effect in _effectOrder)
            effect.Attach();
        ConnectHero();
    }

    public override void _ExitTree()
    {
        // События захода держит RunController, а он может пережить этот узел: без отписки событие позвало бы
        // эффект, который уже не действует. Модификаторы эффекты снимают с героя сами. Обратный порядок — как
        // деструкторы в C++: последним подключился — первым отключается.
        for (int i = _effectOrder.Count - 1; i >= 0; i--)
            _effectOrder[i].Detach();
        // Герой и его оружие могут пережить контроллер: обработчики-лямбды не привязаны к узлу, снимаем их сами.
        DisconnectHero();
    }

    // ---------- События оружия и щита героя ----------

    // Подписка на героя: смена оружия, щит, сигналы оружия в слотах. Повторный вызов ничего не делает.
    private void ConnectHero()
    {
        if (_heroConnected || _hero == null || _events == null || !IsInstanceValid(_hero))
            return;
        _heroConnected = true;
        _hero.WeaponsChanged += OnHeroWeaponsChanged;
        _hero.Shield.Blocked += OnShieldBlocked;
        HookWeapons();
    }

    private void DisconnectHero()
    {
        if (!_heroConnected)
            return;
        _heroConnected = false;
        // Удалённый объект движка отписки не примет: проверяем, что он ещё жив.
        if (_hero != null && IsInstanceValid(_hero))
        {
            _hero.WeaponsChanged -= OnHeroWeaponsChanged;
            if (IsInstanceValid(_hero.Shield))
                _hero.Shield.Blocked -= OnShieldBlocked;
        }
        foreach ((Weapon weapon, WeaponHooks hooks) in _weaponHooks)
        {
            if (IsInstanceValid(weapon))
                Unhook(weapon, hooks);
        }
        _weaponHooks.Clear();
    }

    private void OnHeroWeaponsChanged() => HookWeapons();

    // Подписаться на оружие в слотах, на которое ещё не подписаны. Прежнее оружие остаётся подписанным, пока его
    // не удалили: стрела, выпущенная до смены, долетает и даёт WeaponHit (как Hero.DamageDealt).
    private void HookWeapons()
    {
        if (_hero == null || _events == null)
            return;

        // Удалённое оружие (замена в слоте) ушло вместе со своими подписками: выбрасываем его из словаря.
        var gone = new List<Weapon>();
        foreach (Weapon weapon in _weaponHooks.Keys)
        {
            if (!IsInstanceValid(weapon))
                gone.Add(weapon);
        }
        foreach (Weapon weapon in gone)
            _weaponHooks.Remove(weapon);

        for (int i = 0; i < Hero.SlotCount; i++)
        {
            if (_hero.GetWeapon(i) is Weapon weapon && !_weaponHooks.ContainsKey(weapon))
                _weaponHooks[weapon] = Hook(weapon, _events);
        }
    }

    // Лямбды помнят своё оружие (замыкание — как лямбда C++ с захватом по значению): событие получает, чьё оно.
    private static WeaponHooks Hook(Weapon weapon, RunCombatEvents events)
    {
        Weapon.HitLandedEventHandler hit = (target, damage, isCritical) => events.RaiseWeaponHit(weapon, target, damage, isCritical);
        Weapon.ProjectileSpawnedEventHandler spawned = projectile => events.RaiseProjectileLaunched(weapon, projectile);
        weapon.HitLanded += hit;
        weapon.ProjectileSpawned += spawned;

        MagicWeapon.StrikePlacedEventHandler? strike = null;
        if (weapon is MagicWeapon magic)
        {
            strike = placed => events.RaiseStrikePlaced(weapon, placed);
            magic.StrikePlaced += strike;
        }
        return new WeaponHooks(hit, spawned, strike);
    }

    private static void Unhook(Weapon weapon, WeaponHooks hooks)
    {
        weapon.HitLanded -= hooks.Hit;
        weapon.ProjectileSpawned -= hooks.Spawned;
        if (hooks.Strike != null && weapon is MagicWeapon magic)
            magic.StrikePlaced -= hooks.Strike;
    }

    // Тип оружия в сигнале щита — число, 0 — неизвестен.
    private void OnShieldBlocked(float absorbed, Vector3 sourcePosition, StatsComponent? attacker, int weaponType) =>
        _events?.RaiseBlocked(absorbed, sourcePosition, attacker, weaponType == 0 ? null : (WeaponType)weaponType);

    // ---------- Предложения и взятие ----------

    /// <summary>
    /// Выбор применяемой: до трёх применяемых, ещё не взятых и подходящих к двум надетым оружиям героя.
    /// Пусто — нечего предлагать (оба слота заняты, набор беден или Setup не прошёл).
    /// </summary>
    public IReadOnlyList<AbilityDef> RollActiveOffer() =>
        _poolSpec == null ? Array.Empty<AbilityDef>() : ToDefs(AbilityOffer.RollActive(_poolSpec, _run, EquippedWeapons(), _rng));

    /// <summary>Обычный выбор после волны: до трёх пассивных и усилений, подходящих к надетому оружию.</summary>
    public IReadOnlyList<AbilityDef> RollRegularOffer() =>
        _poolSpec == null ? Array.Empty<AbilityDef>() : ToDefs(AbilityOffer.RollRegular(_poolSpec, _run, EquippedWeapons(), _rng));

    /// <summary>Сколько раз способность взята в этом заходе.</summary>
    public int TimesTaken(string id) => _run.TimesTaken(id);

    /// <summary>Ресурс способности набора по Id; null — такой нет.</summary>
    public AbilityDef? GetDef(string id) => _defs.GetValueOrDefault(id);

    /// <summary>Эффект взятой способности по Id; null — не взята или без эффекта. Для HUD, проверок и тестовых сцен.</summary>
    public AbilityEffect? GetEffect(string id) => _effects.GetValueOrDefault(id);

    /// <summary>Можно ли взять способность сейчас (предел, слоты, применяемая для усиления).</summary>
    public bool CanTake(string id) => _poolSpec != null && _poolSpec.TryGet(id, out AbilitySpec? spec) && _run.CanTake(spec);

    /// <summary>
    /// Берёт способность и применяет её эффект. Возвращает false (и пишет предупреждение), если взять нельзя:
    /// нет в наборе, предел исчерпан, нет свободного слота, Setup не прошёл. Тот же путь у экрана выбора
    /// (через RunController.ChooseAbility) и у тестовой сцены.
    /// </summary>
    public bool Take(string id)
    {
        if (_poolSpec == null || _hero == null)
        {
            GD.PushWarning($"{Name}: способность {id} не взята — Setup не прошёл.");
            return false;
        }
        if (!_poolSpec.TryGet(id, out AbilitySpec? spec) || !_defs.TryGetValue(id, out AbilityDef? def))
        {
            GD.PushWarning($"{Name}: способности {id} нет в наборе.");
            return false;
        }
        if (!_run.CanTake(spec))
        {
            GD.PushWarning($"{Name}: способность {id} взять нельзя (взята {_run.TimesTaken(id)} из {spec.MaxTakes} или нет слота).");
            return false;
        }

        _run.Take(spec);
        int times = _run.TimesTaken(id);
        TakeEffect(def, times);

        EmitSignalAbilityTaken(id, times);
        if (_run.SlotOf(id) is { } slot)
            EmitSignalActiveSlotFilled(SlotIndex(slot), id);
        return true;
    }

    // Эффект одного взятия: при первом взятии создать (ресурс сам знает, какой у него эффект — виртуальный вызов,
    // как в C++), отдать контекст и подключить, если контроллер в дереве; затем сообщить о взятии.
    private void TakeEffect(AbilityDef def, int times)
    {
        if (!_effects.TryGetValue(def.Id, out AbilityEffect? effect))
        {
            effect = def.CreateEffect();
            if (effect == null)
            {
                GD.PushWarning($"{Name}: у способности {def.Id} ({def.GetType().Name}) нет эффекта, взята без действия.");
                return;
            }
            if (def.Kind == AbilityKind.Active && effect is not ActiveAbilityEffect)
                GD.PushError($"{Name}: эффект применяемой {def.Id} — не ActiveAbilityEffect, по Q/E она не применится.");

            effect.Bind(_context!);
            _effects[def.Id] = effect;
            _effectOrder.Add(effect);
            // Сначала взятие, потом подключение: OnAttached вешает всё сразу за TimesTaken взятий.
            effect.Take(times);
            if (IsInsideTree())
                effect.Attach();
            return;
        }

        effect.Take(times);
    }

    // ---------- Слоты Q и E ----------

    /// <summary>Ресурс способности в слоте (0 — Q, 1 — E); null — слот пуст или номер вне диапазона.</summary>
    public AbilityDef? GetSlotDef(int slot)
    {
        if (slot < 0 || slot >= SlotCount)
            return null;
        AbilitySpec? spec = _run.GetSlot(ToActiveSlot(slot));
        return spec == null ? null : _defs.GetValueOrDefault(spec.Id);
    }

    /// <summary>Сколько секунд осталось до конца перезарядки слота; 0 — готов.</summary>
    public float GetCooldownLeft(int slot) => slot >= 0 && slot < SlotCount ? _cooldownLeft[slot] : 0f;

    /// <summary>Доля перезарядки, что ещё осталась: 1 — только что применена, 0 — готова.</summary>
    public float GetCooldownFraction(int slot)
    {
        if (slot < 0 || slot >= SlotCount || _cooldownTotal[slot] <= 0f)
            return 0f;
        return Mathf.Clamp(_cooldownLeft[slot] / _cooldownTotal[slot], 0f, 1f);
    }

    /// <summary>Цена слота в мане; 0 — слот пуст или способность без цены.</summary>
    public float GetManaCost(int slot) => GetSlotEffect(slot)?.ManaCost ?? 0f;

    // Эффект применяемой в слоте; null — слот пуст или у способности нет эффекта применяемой.
    private ActiveAbilityEffect? GetSlotEffect(int slot) =>
        GetSlotDef(slot) is AbilityDef def ? _effects.GetValueOrDefault(def.Id) as ActiveAbilityEffect : null;

    /// <summary>Хватает ли маны на способность слота. Пустой слот — true (тратить нечего).</summary>
    public bool HasManaFor(int slot) => _hero == null || _hero.Mana.CanSpend(GetManaCost(slot));

    public override void _UnhandledInput(InputEvent @event)
    {
        // IsActionPressed без allowEcho не видит повторов зажатой клавиши: одно нажатие — одно применение.
        int slot = @event.IsActionPressed(InputActions.Ability1) ? 0
            : @event.IsActionPressed(InputActions.Ability2) ? 1
            : -1;
        if (slot < 0)
            return;

        GetViewport().SetInputAsHandled();
        TryUseSlot(slot);
    }

    public override void _PhysicsProcess(double delta)
    {
        // Перезарядка — по физическим кадрам, как задержки оружия: ход зависит только от числа кадров.
        for (int i = 0; i < SlotCount; i++)
        {
            if (_cooldownLeft[i] <= 0f)
                continue;
            _cooldownLeft[i] -= (float)delta;
            if (_cooldownLeft[i] <= CooldownEpsilon)
                _cooldownLeft[i] = 0f;
        }
    }

    /// <summary>
    /// Применяет способность слота (0 — Q, 1 — E): тот же путь, что клавиша. Возвращает false и ничего не тратит,
    /// если слот пуст, идёт перезарядка, не хватает маны, герой мёртв или заход окончен (Enabled == false).
    /// </summary>
    public bool TryUseSlot(int slot)
    {
        if (!Enabled || _hero == null || !IsInstanceValid(_hero) || _hero.IsDead)
            return false;
        if (GetSlotEffect(slot) is not ActiveAbilityEffect effect || _cooldownLeft[slot] > 0f)
            return false;
        if (!effect.CanActivate())
            return false;

        // Мана тратится, только если её хватает; иначе ничего не тратится и перезарядка не идёт.
        if (!_hero.Mana.TrySpend(effect.ManaCost))
            return false;

        _cooldownTotal[slot] = effect.Cooldown;
        _cooldownLeft[slot] = effect.Cooldown;
        effect.Activate();
        EmitSignalActiveUsed(slot, effect.Def.Id);
        return true;
    }

    // ---------- Вспомогательное ----------

    // Типы двух надетых оружий героя; пустой слот не даёт ничего. yield return — ленивая последовательность,
    // как генератор: элементы выдаются по одному при обходе.
    private IEnumerable<WeaponType> EquippedWeapons()
    {
        if (_hero == null)
            yield break;
        for (int i = 0; i < Hero.SlotCount; i++)
        {
            if (_hero.GetWeapon(i)?.Def is WeaponDef def)
                yield return def.Type;
        }
    }

    private List<AbilityDef> ToDefs(IReadOnlyList<AbilitySpec> specs)
    {
        var defs = new List<AbilityDef>(specs.Count);
        foreach (AbilitySpec spec in specs)
        {
            if (_defs.TryGetValue(spec.Id, out AbilityDef? def))
                defs.Add(def);
        }
        return defs;
    }

    private static ActiveSlot ToActiveSlot(int slot) => (ActiveSlot)(slot + 1);

    private static int SlotIndex(ActiveSlot slot) => (int)slot - 1;
}
