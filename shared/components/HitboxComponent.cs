using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Stats;
using Godot;

namespace Game.Shared;

/// <summary>
/// Зона атаки. Каждое включение бьёт каждую попавшую в неё HurtboxComponent не больше одного раза.
/// Слоя у зоны нет, маску выставляет сцена владельца: Layers.EnemyHurtbox у атак героя, Layers.HeroHurtbox у атак врагов.
/// Урон считает DamageCalculator: урон оружия, характеристики атакующего и цели, правила боя.
/// </summary>
[GlobalClass]
public partial class HitboxComponent : Area3D
{
    /// <summary>Урон нанесён: сколько снято (после брони) и был ли удар критическим.</summary>
    [Signal] public delegate void HitLandedEventHandler(HurtboxComponent target, float damage, bool isCritical);

    /// <summary>
    /// Удар целиком поглотил перехватчик цели (щит): до здоровья не дошло ничего, HitLanded не приходит.
    /// Засчитывается в MaxTargets так же, как нанесённый удар. absorbed — сколько поглощено.
    /// </summary>
    [Signal] public delegate void HitAbsorbedEventHandler(HurtboxComponent target, float absorbed);

    /// <summary>Урон оружия: до усиления характеристикой, крита и брони.</summary>
    [Export] public float Damage { get; set; } = 10f;

    /// <summary>Тип оружия: какая характеристика атакующего усиливает урон. В .tres хранится числом.</summary>
    [Export] public WeaponType WeaponType { get; set; } = WeaponType.Melee;

    /// <summary>Числа формулы урона. Без них зона бьёт сырым Damage и один раз предупреждает об этом.</summary>
    [Export] public CombatRulesDef? CombatRules { get; set; }

    /// <summary>Характеристики атакующего. Если не заданы, атакующий считается без усиления и крита.</summary>
    [Export] public StatsComponent? AttackerStats { get; set; }

    /// <summary>
    /// Сколько целей зона может задеть за одно включение; 0 — без ограничения. Считаются нанесённые удары
    /// (HitLanded) и поглощённые щитом целиком (HitAbsorbed): по мёртвой цели удар не засчитывается.
    /// На последнем засчитанном ударе зона выключается сама, поэтому из двух целей, вошедших в один кадр,
    /// удар получает одна. Снаряд ставит 1.
    /// </summary>
    [Export] public int MaxTargets { get; set; }

    /// <summary>
    /// Неблокируемый удар: зона получения урона не зовёт перехватчик цели (щит), урон идёт как без щита,
    /// HitBlocked и HitAbsorbed не приходят. Ставит удар по площади (AreaStrike): от него уходят ногами.
    /// Исключение — барьер мага (IHitGuard.CatchesUnblockable): он принимает и неблокируемый удар.
    /// </summary>
    [Export] public bool Unblockable { get; set; }

    /// <summary>Каждый удар зоны критический при любом шансе. Ставит талант «На краю» через оружие ближнего боя.</summary>
    public bool AlwaysCritical { get; set; }

    /// <summary>Зерно генератора крита; 0 — случайное. Для воспроизводимых проверок.</summary>
    [Export] private int _critSeed;

    /// <summary>Атакующий: от его позиции считается отброс. Если не задан, берётся позиция самой зоны.</summary>
    // Тип с ? — ссылка, которая может быть null; без ? компилятор предупреждает о null (аналог T* против T& в C++).
    [Export] private Node3D? _origin;

    // Блок «без характеристик» для атакующего или цели без StatsComponent: все значения 0.
    // static readonly — один объект на всю программу, как static const в C++. Его никто не меняет.
    private static readonly StatBlock NeutralStats = new(new StatRules(new Dictionary<StatId, DerivedStatRule>()));

    // HashSet — хеш-множество, как std::unordered_set в C++. Сравнивает узлы по ссылке.
    private readonly HashSet<HurtboxComponent> _alreadyHit = new();

    private bool _active;
    private int _landedCount;
    private System.Random _rng = new();
    private bool _warnedNoRules;

    // Запись правил для Core и ресурс, из которого она сделана: пересоздаётся, если ресурс подменили.
    private Game.Core.Combat.CombatRules? _rulesSpec;
    private CombatRulesDef? _rulesSpecSource;

    public override void _Ready()
    {
        if (_critSeed != 0)
            _rng = new System.Random(_critSeed);

        CollisionLayer = 0;
        // Monitoring и Monitorable нельзя менять, пока движок рассылает сигналы входа и выхода зон, а узел может
        // появиться как раз из такого обработчика (враг или снаряд по сигналу Died). SetDeferred откладывает
        // запись до конца кадра (в C++ — как поставить лямбду в очередь главного цикла).
        SetDeferred(Area3D.PropertyName.Monitorable, false);
        SetDeferred(Area3D.PropertyName.Monitoring, false);

        // Обход пересечений нужен только в первом физическом кадре после Activate, в остальное время выключен.
        SetPhysicsProcess(false);

        // Подписка на собственный сигнал: источник и подписчик живут одинаково, отписка не нужна.
        AreaEntered += OnAreaEntered;
    }

    /// <summary>
    /// Включает зону и забывает, кого уже била. Заденет и зоны, что пересекаются с ней сейчас,
    /// и те, что войдут, пока она включена. Повторный вызов без Deactivate — снова новый удар по всем.
    /// Срабатывание — на ближайшем физическом кадре.
    /// </summary>
    public void Activate()
    {
        _alreadyHit.Clear();
        _landedCount = 0;
        _active = true;
        SetDeferred(Area3D.PropertyName.Monitoring, true);
        // Если зона уже была включена, движок не пришлёт AreaEntered по тем, кто внутри:
        // их подберёт обход GetOverlappingAreas в следующем физическом кадре.
        SetPhysicsProcess(true);
    }

    /// <summary>
    /// Продолжает удар: включает зону снова, но помнит, кого уже била с последнего Activate (их не ударит), а счёт
    /// MaxTargets начинает заново. Для снаряда, который летит дальше после попадания (пробивание, рикошет): с
    /// MaxTargets = 1 зона выключается на каждой цели, и в один кадр засчитывается одна цель.
    /// Срабатывание — на ближайшем физическом кадре.
    /// </summary>
    public void Resume()
    {
        _landedCount = 0;
        _active = true;
        SetDeferred(Area3D.PropertyName.Monitoring, true);
        SetPhysicsProcess(true);
    }

    /// <summary>Перезапускает генератор крита с этим зерном: дальше последовательность критов повторяема.</summary>
    public void SetCritSeed(int seed)
    {
        _rng = new System.Random(seed);
    }

    /// <summary>
    /// Отдаёт зоне чужой генератор крита: оружие передаёт свой всем своим зонам и снарядам,
    /// чтобы с одним зерном вся серия ударов повторялась.
    /// </summary>
    public void SetCritRandom(System.Random rng)
    {
        _rng = rng;
    }

    /// <summary>Выключает зону. Удары прекращаются сразу, даже до конца кадра.</summary>
    public void Deactivate()
    {
        _active = false;
        SetPhysicsProcess(false);
        SetDeferred(Area3D.PropertyName.Monitoring, false);
    }

    public override void _PhysicsProcess(double delta)
    {
        SetPhysicsProcess(false);
        if (!_active || !Monitoring)
            return;

        // Список пересечений движок обновляет на шаге физики; здесь он отражает прошлый шаг.
        // Свежевключённая зона его ещё не заполнила — её цели придут через AreaEntered.
        foreach (Area3D area in GetOverlappingAreas())
            TryHit(area);
    }

    private void OnAreaEntered(Area3D area) => TryHit(area);

    private void TryHit(Area3D area)
    {
        // Проверка типа с объявлением переменной: как dynamic_cast с проверкой на nullptr в C++.
        if (!_active || area is not HurtboxComponent hurtbox)
            return;

        // Add возвращает false, если элемент уже был: второй удар по той же цели за включение не проходит.
        // Цель считается задетой, даже если урон не прошёл (мёртвая): повторно в это включение её не трогаем.
        if (!_alreadyHit.Add(hurtbox))
            return;

        Vector3 source = _origin?.GlobalPosition ?? GlobalPosition;
        (float damage, bool isCritical) = ComputeDamage(hurtbox);
        // Источник с атакующим и типом оружия: перехватчик цели (щит героя) узнаёт, чей удар принял.
        HitResult result = hurtbox.TakeHitFrom(damage, new HitSource(source, AttackerStats, WeaponType), Unblockable, isCritical);
        if (!result.IsDealt && !result.IsFullyAbsorbed)
            return;

        // Выключаем до сигнала: обработчик HitLanded или HitAbsorbed может удалить владельца зоны (снаряд),
        // а вторая цель этого же кадра уже не должна пройти проверку _active.
        _landedCount++;
        if (MaxTargets > 0 && _landedCount >= MaxTargets)
            Deactivate();

        if (result.IsFullyAbsorbed)
        {
            EmitSignalHitAbsorbed(hurtbox, result.Absorbed);
            return;
        }
        // В HitLanded — урон, дошедший до здоровья: при частичном блоке щитом это остаток, без щита — весь удар.
        EmitSignalHitLanded(hurtbox, result.Dealt, isCritical);
    }

    // Кортеж (float, bool) — как std::pair<float, bool>, только с именами полей и разбором в переменные.
    private (float Damage, bool IsCritical) ComputeDamage(HurtboxComponent hurtbox)
    {
        if (CombatRules == null)
        {
            if (!_warnedNoRules)
            {
                GD.PushWarning($"{Name}: не задан CombatRules, урон идёт без формулы: {Damage}.");
                _warnedNoRules = true;
            }
            return (Damage, false);
        }

        if (_rulesSpec == null || _rulesSpecSource != CombatRules)
        {
            _rulesSpec = CombatRules.ToSpec();
            _rulesSpecSource = CombatRules;
        }

        DamageResult result = DamageCalculator.Calculate(
            Damage,
            WeaponType,
            AttackerStats?.Block ?? NeutralStats,
            hurtbox.Stats?.Block ?? NeutralStats,
            _rulesSpec,
            _rng,
            AlwaysCritical);
        return (result.Amount, result.IsCritical);
    }
}
