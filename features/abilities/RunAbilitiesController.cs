using System;
using System.Collections.Generic;
using Game.Core.Abilities;
using Game.Core.Combat;
using Game.Core.Stats;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Способности одного захода: владеет <see cref="RunAbilities"/> (что взято и что в слотах Q и E), строит предложения
/// по набору <see cref="AbilityPoolDef"/>, применяет эффекты взятых способностей к герою и по Q/E применяет
/// способность слота (мана, перезарядка). Узел в run.tscn, дочерний RunController; RunController зовёт
/// <see cref="Setup"/> до старта захода. Новый заход — перезагрузка сцены: всё состояние создаётся заново.
/// </summary>
/// <remarks>
/// <para>
/// Эффекты сделаны «в лоб», без общей абстракции (CLAUDE.md, «Сознательно отложено»): что делать с каждой
/// способностью, решает switch по типу её ресурса. Огненный шар — применяемая по Q/E, шанс крита — модификатор
/// характеристики на каждое взятие, раздвоение стрелы — подписка на «при выстреле» (<see cref="RunCombatEvents"/>).
/// </para>
/// <para>
/// Слоты в открытых методах — числа 0 (Q) и 1 (E), чтобы их видел GDScript; в Core это <see cref="ActiveSlot"/>.
/// Ввод Q/E читается в _UnhandledInput: клавиша, забранная интерфейсом, способность не применяет.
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
    private RunCombatEvents? _events;
    private Random _rng = new();
    private AbilityPool? _poolSpec;

    // Единственное состояние способностей захода: что взято и что в слотах.
    private readonly RunAbilities _run = new();

    // Ресурсы набора по Id: Core отдаёт AbilitySpec, а эффекту и интерфейсу нужен ресурс с числами.
    // Dictionary — хеш-таблица, как std::unordered_map.
    private readonly Dictionary<string, AbilityDef> _defs = new();

    // Перезарядка слотов, с: сколько осталось и сколько было всего (для доли на значке).
    private readonly float[] _cooldownLeft = new float[SlotCount];
    private readonly float[] _cooldownTotal = new float[SlotCount];

    // Раздвоение стрелы взято: его числа. null — не взято.
    private SplitArrowDef? _splitArrow;

    // На ShotFired подписаны сейчас (между _EnterTree и _ExitTree после Setup).
    private bool _subscribed;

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
            if (def != null)
                _defs[def.Id] = def;
        }

        _hero = hero;
        _events = events;
        _rng = rng;
        Subscribe();
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: подписка снята в _ExitTree, восстанавливаем. До Setup подписываться не на что.
        if (_events != null)
            Subscribe();
    }

    public override void _ExitTree()
    {
        // События захода держит RunController, а он может пережить этот узел: без отписки событие позвало бы удалённый объект.
        if (_events != null && _subscribed)
            _events.ShotFired -= OnShotFired;
        _subscribed = false;
    }

    private void Subscribe()
    {
        if (_events == null || _subscribed)
            return;
        _events.ShotFired += OnShotFired;
        _subscribed = true;
    }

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
        ApplyTakeEffect(def);

        EmitSignalAbilityTaken(id, times);
        if (_run.SlotOf(id) is { } slot)
            EmitSignalActiveSlotFilled(SlotIndex(slot), id);
        return true;
    }

    // Эффект одного взятия. switch по типу ресурса — как цепочка dynamic_cast в C++; общего интерфейса нет намеренно.
    private void ApplyTakeEffect(AbilityDef def)
    {
        switch (def)
        {
            case CritChanceDef crit:
                // Модификатор на каждое взятие; источник — этот узел: снять все разом можно RemoveBySource(this).
                // Новый заход — новая сцена и новый герой, так что снимать их сейчас не нужно.
                _hero!.Stats.Block.AddModifier(new Modifier(StatId.CritChance, ModifierKind.Flat, crit.BonusPerTake, this));
                break;
            case SplitArrowDef split:
                // Дальше работает по событию «при выстреле» (OnShotFired).
                _splitArrow = split;
                break;
            case FireballDef:
                // Применяемая: встала в слот, применяется по Q/E (TryUseSlot).
                break;
            default:
                GD.PushWarning($"{Name}: у способности {def.Id} ({def.GetType().Name}) нет эффекта, взята без действия.");
                break;
        }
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
    public float GetManaCost(int slot) => GetSlotDef(slot) switch
    {
        // switch-выражение по типу: как цепочка dynamic_cast, только возвращает значение.
        FireballDef fireball => fireball.ManaCost,
        _ => 0f,
    };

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
        if (GetSlotDef(slot) is not AbilityDef def || _cooldownLeft[slot] > 0f)
            return false;

        bool used = def switch
        {
            FireballDef fireball => TryCastFireball(fireball, slot),
            _ => false,
        };
        if (used)
            EmitSignalActiveUsed(slot, def.Id);
        return used;
    }

    // ---------- Огненный шар ----------

    private bool TryCastFireball(FireballDef def, int slot)
    {
        Hero hero = _hero!;
        if (def.ProjectileScene == null || def.ExplosionScene == null)
        {
            GD.PushError($"{Name}: в {def.Id} не задана сцена снаряда или взрыва, шар не вылетит.");
            return false;
        }

        // Мана тратится, только если её хватает; иначе ничего не тратится и перезарядка не идёт.
        if (!hero.Mana.TrySpend(def.ManaCost))
            return false;

        _cooldownTotal[slot] = def.Cooldown;
        _cooldownLeft[slot] = def.Cooldown;

        // Шар вылетает с оси героя на высоте прицела и летит по горизонтали в точку прицела, но не дальше MaxRange.
        // Без прицела (курсор у ног) — вперёд по взгляду на всю дальность.
        Vector3 feet = hero.GlobalPosition;
        Vector3 origin = feet + Vector3.Up * hero.AimPlaneHeight;
        Vector3 forward = -hero.GlobalBasis.Z;
        forward.Y = 0f;
        forward = forward.IsZeroApprox() ? Vector3.Forward : forward.Normalized();

        Vector3 toTarget = hero.HasAim ? hero.AimPoint - origin : forward * def.MaxRange;
        toTarget.Y = 0f;
        float distance = toTarget.Length();
        Vector3 direction = distance > 0.001f ? toTarget / distance : forward;
        float range = Mathf.Min(distance, def.MaxRange);

        // Туда же, куда оружие героя кладёт снаряды: узел мира, который переживает смену оружия.
        Node parent = hero.ProjectileParent ?? GetTree().CurrentScene ?? GetTree().Root;
        var projectile = def.ProjectileScene.Instantiate<FireballProjectile>();
        projectile.SetupExplosion(def.ExplosionScene, parent, def.Radius, def.Damage, hero.Stats, feet.Y);
        parent.AddChild(projectile);
        projectile.Launch(new ProjectileLaunch
        {
            Position = origin,
            Direction = direction,
            Speed = def.Speed,
            MaxRange = range,
            // Сам снаряд не бьёт: урон один раз, от взрыва (см. FireballProjectile).
            Damage = 0f,
            WeaponType = WeaponType.Magic,
            AttackerStats = hero.Stats,
            TargetHurtboxMask = Layers.EnemyHurtbox,
        });
        return true;
    }

    // ---------- Раздвоение стрелы ----------

    private void OnShotFired(Weapon weapon, Projectile projectile)
    {
        // Только обычный выстрел дальнобойного оружия: вторая стрела ProjectileFired не шлёт и сюда не приходит.
        // Тип оружия смотрим на каждом выстреле, поэтому смена на меч и обратно на лук ничего не ломает.
        if (_splitArrow == null || weapon is not RangedWeapon ranged || weapon.Def?.Type != WeaponType.Ranged)
            return;

        float angle = Mathf.DegToRad(_splitArrow.SpreadDegrees);
        Vector3 direction = projectile.Direction.Rotated(Vector3.Up, angle);
        ranged.FireExtraProjectile(projectile.GlobalPosition, direction, _splitArrow.DamageFactor);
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
