using Game.Core.Combat;
using Game.Shared;
using Godot;

namespace Game.Weapons;

/// <summary>
/// Общий вид оружия для владельца: герой (и позже враги) пользуется оружием через этот класс, не зная его типа.
/// Ставится дочерним узлом владельца в его начало координат; «вперёд» — локальная −Z владельца.
/// О владельце не знает: характеристики приходят через SetWielder, скорость атаки — через AttackSpeed,
/// куда класть снаряды — через ProjectileParent.
/// Числа берутся из WeaponDef: в _Ready, если ресурс задан в сцене, или вызовом Setup при создании оружия.
/// </summary>
// abstract — как класс с чисто виртуальными функциями в C++: сам узел создать нельзя, только наследника.
// Сцена оружия всегда держит скрипт наследника (MeleeWeapon и другие).
public abstract partial class Weapon : Node3D
{
    /// <summary>Атака начата. Владелец по нему запускает клип атаки.</summary>
    [Signal] public delegate void AttackStartedEventHandler();

    /// <summary>Атака кончилась сама или прервана (Cancel, выключение).</summary>
    [Signal] public delegate void AttackEndedEventHandler();

    /// <summary>Урон нанесён любой зоной атаки или любым снарядом этого оружия: сколько снято и был ли крит.</summary>
    [Signal] public delegate void HitLandedEventHandler(HurtboxComponent target, float damage, bool isCritical);

    /// <summary>
    /// Обычная атака выпустила снаряд (SpawnProjectile): стрела лука, наводящийся снаряд посоха. Приходит сразу
    /// после запуска, снаряд ещё в точке вылета. Дополнительные снаряды (SpawnExtraProjectile) его не шлют:
    /// способность, которая отвечает на выстрел новым снарядом, не вызовет сама себя.
    /// </summary>
    [Signal] public delegate void ProjectileFiredEventHandler(Projectile projectile);

    /// <summary>
    /// Оружие выпустило любой снаряд: обычный (SpawnProjectile, до ProjectileFired) и дополнительный способности
    /// (SpawnExtraProjectile, вторая стрела раздвоения). Приходит сразу после запуска, снаряд ещё в точке вылета.
    /// Нужен способностям, которые меняют сам снаряд (пробивание, рикошет, шаг 8): им важна и вторая стрела.
    /// </summary>
    [Signal] public delegate void ProjectileSpawnedEventHandler(Projectile projectile);

    /// <summary>Описание оружия. Можно задать в сцене или передать в Setup.</summary>
    // protected — как в C++: видно наследникам, но не снаружи.
    [Export] protected WeaponDef? _def;

    /// <summary>Кого бьёт оружие: маска зон получения урона. У героя Layers.EnemyHurtbox, у врагов Layers.HeroHurtbox.</summary>
    [Export(PropertyHint.Layers3DPhysics)] public uint TargetHurtboxMask { get; set; } = Layers.EnemyHurtbox;

    private bool _enabled = true;
    private bool _isSetUp;
    private float _attackSpeed = 1f;

    /// <summary>Описание, с которым оружие настроено; null — не настроено.</summary>
    public WeaponDef? Def => _def;

    /// <summary>
    /// Урон оружия сейчас: до усиления характеристикой, крита и брони. Setup пишет сюда Def.Damage;
    /// предмет высокого уровня (шаг 9) перепишет число после Setup. Ресурс при этом не меняется.
    /// </summary>
    public float Damage { get; set; }

    /// <summary>Дальность, м. Setup пишет сюда Def.Range.</summary>
    public float Range { get; protected set; }

    /// <summary>
    /// Множитель скорости атаки от характеристики владельца: 2 — все тайминги оружия вдвое короче.
    /// Не путать с WeaponDef.AttackSpeed (ударов в секунду у самого оружия). Не положительное значение считается за 1.
    /// </summary>
    public float AttackSpeed
    {
        get => _attackSpeed;
        set => _attackSpeed = value > 0f ? value : 1f;
    }

    /// <summary>
    /// Куда класть снаряды и эффекты в мире, чтобы они не двигались вместе с владельцем и не пропадали
    /// со сменой оружия. Если не задан — текущая сцена дерева.
    /// </summary>
    public Node? ProjectileParent { get; set; }

    /// <summary>Выключенное оружие не начинает атаку. Выключение прерывает текущую атаку (Cancel).</summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (!value)
                Cancel();
        }
    }

    /// <summary>
    /// Идёт видимое действие атаки, которое нельзя развернуть: замах меча, натяжение лука до вылета стрелы,
    /// каст посоха. Владелец в это время не поворачивается и бежит медленнее. Задержка до следующей атаки
    /// сюда не входит: оружие «не готово» (TryAttack вернёт false), но не «занято».
    /// </summary>
    public abstract bool IsBusy { get; }

    /// <summary>
    /// Сколько длится видимое действие атаки при скорости атаки 1, с: у меча замах, у лука цикл выстрела,
    /// у посоха каст. Владелец подгоняет под него скорость клипа атаки: длина клипа / (ActionDuration / AttackSpeed).
    /// 0 — длительность неизвестна, клип идёт с обычной скоростью.
    /// </summary>
    public virtual float ActionDuration => 0f;

    /// <summary>Характеристики владельца: от них усиление урона и крит. null — владелец без характеристик.</summary>
    protected StatsComponent? Wielder { get; private set; }

    /// <summary>
    /// Генератор крита. Один на оружие: его получают все зоны атаки и снаряды этого оружия,
    /// поэтому с одним зерном (SetCritSeed) последовательность критов повторяется.
    /// </summary>
    protected System.Random CritRandom { get; private set; } = new();

    public override void _Ready()
    {
        // Оружие, созданное из кода, могли настроить до добавления в дерево: тогда второй раз не настраиваем,
        // иначе Setup затёр бы урон, записанный после него.
        if (_isSetUp)
            return;

        if (_def != null)
            Setup(_def);
        else
            GD.PushError($"{Name}: не задан WeaponDef (_def), оружие без чисел. Задайте его в сцене или вызовите Setup.");
    }

    /// <summary>
    /// Применяет числа описания: урон, дальность и то, что нужно наследнику. Можно звать до и после
    /// добавления в дерево. Урон из описания затирает прежний Damage.
    /// </summary>
    // virtual — как virtual в C++: наследник переопределяет через override и обычно зовёт base.Setup(def).
    public virtual void Setup(WeaponDef def)
    {
        _def = def;
        _isSetUp = true;
        Damage = def.Damage;
        Range = def.Range;
    }

    /// <summary>Характеристики того, кто держит оружие.</summary>
    public virtual void SetWielder(StatsComponent stats)
    {
        Wielder = stats;
    }

    /// <summary>
    /// Перезапускает генератор крита с этим зерном: для воспроизводимых проверок. Действует сразу:
    /// новый генератор уходит во все зоны оружия (OnCritRandomChanged) и во все следующие снаряды.
    /// Снаряды, уже летящие, держат прежний.
    /// </summary>
    public void SetCritSeed(int seed)
    {
        CritRandom = new System.Random(seed);
        OnCritRandomChanged();
    }

    /// <summary>
    /// CritRandom заменён. Наследник с постоянными зонами атаки передаёт его в них (HitboxComponent.SetCritRandom).
    /// </summary>
    protected virtual void OnCritRandomChanged()
    {
    }

    /// <summary>
    /// Начинает атаку по прицелу владельца. Ближний бой бьёт вперёд по взгляду владельца и прицел не смотрит;
    /// дальнобойное стреляет по горизонтали в сторону aim.AimPoint; удар по площади ставится в aim.FloorPoint
    /// (без прицела это ноги владельца). Возвращает false, если атака не начата
    /// (выключено, идёт атака, не кончилась задержка).
    /// </summary>
    // in — передача по ссылке только для чтения, как const WeaponAim& в C++: структура не копируется.
    public abstract bool TryAttack(in WeaponAim aim);

    /// <summary>
    /// То же, что TryAttack, с прицелом из двух точек (HasAim = true). Для проверок из GDScript, где WeaponAim
    /// не виден, и для владельцев без своего расчёта прицела.
    /// </summary>
    public bool TryAttackAt(Vector3 aimPoint, Vector3 floorPoint) => TryAttack(new WeaponAim(aimPoint, floorPoint, true));

    /// <summary>Прерывает атаку и шлёт AttackEnded. Без атаки ничего не делает. Задержку не сбрасывает.</summary>
    public abstract void Cancel();

    /// <summary>Пересылает попадание своей зоны атаки или снаряда в HitLanded оружия.</summary>
    protected void RelayHit(HurtboxComponent target, float damage, bool isCritical)
    {
        EmitSignalHitLanded(target, damage, isCritical);
    }

    /// <summary>Узел, куда класть снаряды: ProjectileParent, иначе текущая сцена, иначе корень дерева.</summary>
    protected Node GetProjectileParent()
    {
        // ?? — «если слева null, взять правое», цепочкой: как a ? a : (b ? b : c) в C++.
        return ProjectileParent ?? GetTree().CurrentScene ?? GetTree().Root;
    }

    /// <summary>
    /// Создаёт снаряд из сцены, кладёт его в GetProjectileParent и запускает с числами этого оружия:
    /// урон Damage, тип Def.Type, дальность Range, характеристики владельца, маска целей, общий генератор крита.
    /// Попадания снаряда приходят в HitLanded оружия. Возвращает снаряд: наследник может донастроить его
    /// (например, задать цель наводящемуся) до ближайшего физического кадра.
    /// </summary>
    protected Projectile SpawnProjectile(PackedScene scene, Vector3 position, Vector3 direction, float speed)
    {
        Projectile projectile = SpawnExtraProjectile(scene, position, direction, speed, 1f);
        EmitSignalProjectileFired(projectile);
        return projectile;
    }

    /// <summary>
    /// То же, что SpawnProjectile, но без сигнала ProjectileFired и с множителем урона: дополнительный снаряд
    /// способности (вторая стрела раздвоения). Попадания так же приходят в HitLanded оружия.
    /// ProjectileSpawned приходит и здесь (у обычного снаряда — тоже отсюда, до ProjectileFired).
    /// </summary>
    protected Projectile SpawnExtraProjectile(PackedScene scene, Vector3 position, Vector3 direction, float speed, float damageFactor)
    {
        var projectile = scene.Instantiate<Projectile>();
        GetProjectileParent().AddChild(projectile);
        projectile.Launch(new ProjectileLaunch
        {
            Position = position,
            Direction = direction,
            Speed = speed,
            MaxRange = Range,
            Damage = Damage * damageFactor,
            WeaponType = _def?.Type,
            AttackerStats = Wielder,
            TargetHurtboxMask = TargetHurtboxMask,
            CritRandom = CritRandom,
        });
        // Снаряд живёт отдельно и может пережить оружие (смена оружия, смерть врага-стрелка). Подписка через `+=`
        // хранится внутри снаряда и после удаления оружия упала бы с ObjectDisposedException. Поэтому подписка
        // движковая: Connect с Callable, чей объект — это оружие; движок сам рвёт связь, когда оружие удаляют.
        // Callable.From — обёртка над делегатом, как std::function, но известная движку.
        projectile.Connect(Projectile.SignalName.Hit, Callable.From<HurtboxComponent, float, bool>(RelayHit));
        EmitSignalProjectileSpawned(projectile);
        return projectile;
    }
}
