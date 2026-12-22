using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Stats;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Player;

/// <summary>
/// Герой: бег на WASD, поворот к курсору, атака оружием по ЛКМ, смешивание анимаций по скорости.
/// Здоровье в дочернем HealthComponent; на нуле герой умирает и шлёт Died.
/// Характеристики в дочернем StatsComponent: из них запас здоровья, скорость бега, скорость атаки и урон оружия.
/// Оружие — любой наследник Weapon: герой зовёт TryAttack с точкой прицела и слушает AttackStarted, не зная типа.
/// Щит (дочерний Shield) поднимается, пока зажата ПКМ, и только с оружием ближнего боя: с ним герой идёт медленнее
/// и не атакует, а удары спереди перехватывает щит через HurtboxComponent.Guard.
/// </summary>
public partial class Hero : CharacterBody3D
{
    [Signal] public delegate void DiedEventHandler();

    /// <summary>
    /// Оружие героя нанесло урон: удар меча, попадание снаряда. Пересылает Weapon.HitLanded текущего оружия
    /// и прежнего, пока оно не удалено (стрела, выпущенная до смены оружия, тоже считается).
    /// При смене оружия герой переподписывается сам, внешним подписчикам ничего делать не нужно.
    /// Не путать с уроном по самому герою: его сообщают Health (HealthChanged) и HurtboxComponent (HitTaken).
    /// </summary>
    [Signal] public delegate void DamageDealtEventHandler(HurtboxComponent target, float damage, bool isCritical);

    /// <summary>Стартовые основные характеристики и правила производных.</summary>
    [Export] private HeroDef _def = null!;

    /// <summary>Во сколько раз падает скорость бега во время замаха.</summary>
    [Export] private float _attackMoveFactor = 0.4f;

    /// <summary>Если курсор ближе к герою, чем это расстояние (м), направление взгляда не меняется.</summary>
    [Export] private float _aimDeadZone = 0.3f;

    /// <summary>Высота плоскости прицела над ногами героя, м. Примерно уровень груди врага.</summary>
    [Export] private float _aimPlaneHeight = 1.2f;

    /// <summary>Скорость сглаживания параметра смешивания анимаций, 1/с. Больше — резче.</summary>
    [Export] private float _blendSmoothing = 10f;

    /// <summary>
    /// Множитель скорости клипа удара при скорости атаки 1: клип длиной ~1,07 с должен уложиться в замах оружия.
    /// Итоговая скорость клипа — этот множитель × скорость атаки.
    /// </summary>
    [Export] private float _attackAnimSpeed = 2.1f;

    [Export] private AnimationTree _animationTree = null!;
    [Export] private Weapon _weapon = null!;
    [Export] private HealthComponent _health = null!;
    [Export] private StatsComponent _stats = null!;
    [Export] private HurtboxComponent _hurtbox = null!;
    [Export] private Shield _shield = null!;

    private static readonly StringName BlendPositionParam = "parameters/Move/blend_position";
    private static readonly StringName AttackRequestParam = "parameters/Attack/request";
    private static readonly StringName AttackSpeedParam = "parameters/AttackSpeed/scale";
    private static readonly StringName LifeRequestParam = "parameters/Life/transition_request";
    private static readonly StringName BlockAmountParam = "parameters/Block/blend_amount";
    private static readonly StringName BlockHitRequestParam = "parameters/BlockHit/request";
    private const string LifeAliveState = "alive";
    private const string LifeDeadState = "dead";

    // Текущее оружие, на AttackStarted которого герой подписан: при смене отписываемся от него.
    private Weapon? _boundWeapon;

    // Всё оружие, на HitLanded которого герой подписан: текущее и прежнее, пока его не удалили.
    // HashSet — как std::unordered_set в C++, сравнивает узлы по ссылке.
    private readonly HashSet<Weapon> _hitSubscribed = new();

    private Vector2 _blendPosition;
    private float _blockBlend;
    private bool _isDead;

    // Последняя точка прицела в мире (на плоскости прицела) и есть ли она вообще: её получает оружие при атаке.
    private Vector3 _aimPoint;
    private bool _hasAimPoint;

    // Нажатие attack дошло до _UnhandledInput (его не забрал интерфейс), и кнопка ещё держится.
    private bool _attackHeld;

    // То же для block: щелчок ПКМ, забранный интерфейсом, щит не поднимает.
    private bool _blockHeld;

    /// <summary>Здоровье героя: для полоски HP и всего, что слушает HealthChanged и Died.</summary>
    // Свойство только для чтения через =>: снаружи можно взять компонент, но не подменить ссылку.
    public HealthComponent Health => _health;

    /// <summary>Характеристики героя: читать итог, менять базы основных, вешать модификаторы.</summary>
    public StatsComponent Stats => _stats;

    public bool IsDead => _isDead;

    /// <summary>Оружие в руках героя, только для чтения ссылки.</summary>
    // Свойство называется так же, как его тип: в C# это допустимо (в C++ пришлось бы писать class Weapon).
    public Weapon Weapon => _weapon;

    /// <summary>Щит героя: прочность и пробитие для HUD, только для чтения ссылки.</summary>
    public Shield Shield => _shield;

    public override void _Ready()
    {
        AddToGroup(Groups.Hero);

        if (_def?.StatRules == null)
            GD.PushError($"{Name}: не задан HeroDef (_def) или его StatRules. Характеристики героя нулевые.");
        else
            _stats.Setup(_def.StatRules.ToSpec(), _def.Strength, _def.Agility, _def.Intelligence, _def.Endurance);
        // Щит читает максимум прочности из характеристик, поэтому после их Setup; доступность выставит BindWeapon.
        _shield.Setup(_stats);
        _hurtbox.Guard = _shield;
        BindWeapon(_weapon);

        // Узел перехода стартует без выбранного состояния и тогда ничего не выводит: выбираем «жив» явно.
        _animationTree.Set(LifeRequestParam, LifeAliveState);

        // Здоровье — дочерний узел, живёт столько же, сколько герой: отписка не нужна.
        // += на событии C# — подписка, как добавить обработчик в список (в C++ — std::vector<std::function>).
        _health.Died += OnHealthDied;
        _health.HealthChanged += OnHealthChanged;
        // Блок характеристик — объект компонента-ребёнка и живёт столько же: отписка не нужна.
        _stats.Block.Changed += OnStatChanged;
        // Зона получения урона — дочерний узел, отписка не нужна.
        _hurtbox.HitBlocked += OnHitBlocked;
    }

    // Нажатие ловится здесь, а не опросом Input: щелчок, который забрала кнопка интерфейса, сюда не доходит
    // и удара не даёт. Input.IsActionPressed видит кнопку мыши зажатой в любом случае.
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed(InputActions.Attack))
            _attackHeld = true;
        if (@event.IsActionPressed(InputActions.Block))
            _blockHeld = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        // Сначала прицел, потом удар: замах уходит туда, куда указывал курсор в кадре нажатия.
        AimAtScreenPoint(GetViewport().GetMousePosition());
        // Щит до удара: поднятый в этом кадре щит уже не даёт ударить.
        UpdateShield();
        // Удержание ЛКМ бьёт повторно: оружие само откажет, пока идёт замах или задержка.
        // Флаг снимается после попытки удара: короткий щелчок, отпущенный до этого кадра, всё равно бьёт.
        if (_attackHeld)
        {
            TryAttack();
            if (!Input.IsActionPressed(InputActions.Attack))
                _attackHeld = false;
        }
        Move(dt);
        UpdateAnimation(dt);
    }

    /// <summary>
    /// Начинает атаку оружием в последнюю точку прицела. Тот же путь, что и ЛКМ. Возвращает false, если атака не начата
    /// (герой мёртв, поднят щит, оружие отказало).
    /// Без прицела (курсор ещё ни разу не попал на плоскость) точка — впереди героя на дальности оружия.
    /// </summary>
    public bool TryAttack()
    {
        // С поднятым щитом атаковать нельзя (DESIGN.md, 5).
        if (_isDead || _shield.IsRaised)
            return false;

        Vector3 aimPoint = _hasAimPoint
            ? _aimPoint
            : GlobalPosition - GlobalBasis.Z * _weapon.Range + Vector3.Up * _aimPlaneHeight;
        return _weapon.TryAttack(aimPoint);
    }

    /// <summary>
    /// Поворачивает героя к точке на высоте груди (_aimPlaneHeight над ногами), которая видна под экранной точкой.
    /// Запоминает эту точку как точку прицела для оружия; курсор ближе мёртвой зоны прицел сбрасывает.
    /// Во время атаки и после смерти ничего не делает: атака идёт туда, куда герой смотрел при нажатии.
    /// </summary>
    public void AimAtScreenPoint(Vector2 screenPoint)
    {
        if (_isDead || _weapon.IsBusy)
            return;

        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera == null)
            return;

        // Камера наклонена: на уровне ног курсор на груди врага указывает в пол за его спиной,
        // поэтому плоскость поднята на высоту груди.
        var plane = new Plane(Vector3.Up, GlobalPosition.Y + _aimPlaneHeight);
        Vector3? hit = plane.IntersectsRay(camera.ProjectRayOrigin(screenPoint), camera.ProjectRayNormal(screenPoint));
        if (hit is not Vector3 point)
            return;

        Vector3 toPoint = point - GlobalPosition;
        toPoint.Y = 0f;
        if (toPoint.Length() < _aimDeadZone)
        {
            // Курсор у самых ног: взгляд прежний, оружие бьёт вперёд на свою дальность (см. TryAttack).
            _hasAimPoint = false;
            return;
        }

        _aimPoint = point;
        _hasAimPoint = true;

        // Перед героя — локальная −Z (соглашение Godot). Поворот на угол a вокруг Y
        // переводит −Z в (−sin a, 0, −cos a), отсюда a = atan2(−x, −z).
        Rotation = new Vector3(0f, Mathf.Atan2(-toPoint.X, -toPoint.Z), 0f);
    }

    // Поднимает щит, пока держится ПКМ, и опускает, когда её отпустили. Щит сам откажет, пока пробит:
    // если ПКМ всё ещё зажата, он поднимется сам, как только пробитие кончится.
    private void UpdateShield()
    {
        bool wantRaised = _blockHeld && !_isDead && _shield.Available;
        if (wantRaised && !_shield.IsRaised)
        {
            // Поднятие щита прерывает замах: удар и блок одновременно не бывают.
            if (_shield.Raise())
            {
                _weapon.Cancel();
                _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
            }
        }
        else if (!wantRaised && _shield.IsRaised)
        {
            _shield.Lower();
        }

        // Флаг снимается после попытки, как у атаки: короткий щелчок всё равно поднимет щит на кадр.
        if (_blockHeld && !Input.IsActionPressed(InputActions.Block))
            _blockHeld = false;
    }

    private void Move(float dt)
    {
        // GetVector нормирует длину до 1, поэтому по диагонали герой не быстрее.
        // Камера не вращается: «вверх по экрану» — это всегда мировая −Z.
        // Мёртвый герой ввод не читает, но гравитация на него действует.
        Vector2 input = _isDead
            ? Vector2.Zero
            : Input.GetVector(InputActions.MoveLeft, InputActions.MoveRight, InputActions.MoveUp, InputActions.MoveDown);

        float moveSpeed = MoveSpeed;
        float speed = moveSpeed;
        if (_shield.IsRaised)
            speed *= _shield.MoveSpeedFactor;
        else if (_weapon.IsBusy)
            speed *= _attackMoveFactor;

        Vector3 velocity = Velocity;
        velocity.X = input.X * speed;
        velocity.Z = input.Y * speed;
        if (IsOnFloor())
            velocity.Y = 0f;
        else
            velocity += GetGravity() * dt;

        Velocity = velocity;
        MoveAndSlide();
    }

    private void UpdateAnimation(float dt)
    {
        // Скорость в осях героя: X — вправо, Y — вперёд (локальная −Z).
        Vector3 local = GlobalBasis.Inverse() * Velocity;
        // При нулевой скорости бега делить нельзя: 0/0 даёт NaN, а Lerp от NaN уже не восстановится.
        float moveSpeed = MoveSpeed;
        Vector2 target = moveSpeed > 0f ? new Vector2(local.X, -local.Z) / moveSpeed : Vector2.Zero;

        // Экспоненциальное сглаживание: доля пути за кадр не зависит от частоты кадров.
        _blendPosition = _blendPosition.Lerp(target, 1f - Mathf.Exp(-_blendSmoothing * dt));
        _animationTree.Set(BlendPositionParam, _blendPosition);

        // Стойка со щитом смешивается поверх бега только для верхней части тела (фильтр узла Block в hero.tscn).
        float blockTarget = _shield.IsRaised ? 1f : 0f;
        _blockBlend = Mathf.Lerp(_blockBlend, blockTarget, 1f - Mathf.Exp(-_blendSmoothing * dt));
        _animationTree.Set(BlockAmountParam, _blockBlend);
    }

    // Скорость бега из характеристик, м/с. Читается каждый кадр: модификатор действует сразу. Отрицательная — ноль.
    private float MoveSpeed => Mathf.Max(_stats.Block.Get(StatId.MoveSpeed), 0f);

    private void OnStatChanged(StatId id)
    {
        if (id == StatId.AttackSpeed)
            ApplyAttackSpeed();
    }

    // Делает оружие текущим. Прежнее останавливается (Cancel, Enabled = false) и теряет подписку на AttackStarted,
    // но подписка на HitLanded остаётся у каждого оружия героя: стрела, выпущенная до смены, всё равно даст DamageDealt.
    // Сейчас зовётся один раз из _Ready; смена оружия (слоты) пойдёт через него же.
    // Щит доступен только с оружием ближнего боя: при смене на лук или посох он опускается и прячется.
    private void BindWeapon(Weapon weapon)
    {
        if (weapon == _boundWeapon)
            return;

        // IsInstanceValid — узел ещё не удалён движком. -= снимает подписку, как удалить обработчик из списка.
        if (_boundWeapon != null && IsInstanceValid(_boundWeapon))
        {
            _boundWeapon.Cancel();
            _boundWeapon.Enabled = false;
            _boundWeapon.AttackStarted -= OnAttackStarted;
        }

        _weapon = weapon;
        _boundWeapon = weapon;
        weapon.SetWielder(_stats);
        weapon.Enabled = !_isDead;
        // ?. — обращение, только если слева не null: оружие без описания щит не открывает.
        _shield.Available = weapon.Def?.Type == WeaponType.Melee;
        ApplyAttackSpeed();
        weapon.AttackStarted += OnAttackStarted;

        // Подписка на попадания хранится в самом оружии и уходит вместе с ним, когда его удаляют
        // (оружие — дочерний узел героя и живёт не дольше него). Удалённые выбрасываем из списка.
        _hitSubscribed.RemoveWhere(w => !IsInstanceValid(w));
        // Add вернёт false, если оружие уже было: второй подписки (и двойного DamageDealt) не будет.
        if (_hitSubscribed.Add(weapon))
            weapon.HitLanded += OnWeaponHitLanded;
    }

    private void OnWeaponHitLanded(HurtboxComponent target, float damage, bool isCritical)
    {
        EmitSignalDamageDealt(target, damage, isCritical);
    }

    // Оружие само считает не положительную скорость за 1, клип берёт ту же итоговую скорость.
    private void ApplyAttackSpeed()
    {
        _weapon.AttackSpeed = _stats.Block.Get(StatId.AttackSpeed);
        _animationTree.Set(AttackSpeedParam, _attackAnimSpeed * _weapon.AttackSpeed);
    }

    // Щит принял удар: короткий клип отдачи поверх стойки.
    private void OnHitBlocked(float absorbed, Vector3 sourcePosition)
    {
        _animationTree.Set(BlockHitRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Fire);
    }

    private void OnAttackStarted()
    {
        // Перечисление пишется в параметр дерева числом: Variant хранит его как int.
        _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Fire);
    }

    // HealthComponent.Restore() по контракту значит «снова жив»: положительное здоровье у мёртвого героя — оживление.
    private void OnHealthChanged(float current, float max)
    {
        if (!_isDead || current <= 0f)
            return;

        _isDead = false;
        _weapon.Enabled = true;
        // Черновик: оживший герой получает полный, не пробитый щит.
        _shield.Reset();
        _animationTree.Set(LifeRequestParam, LifeAliveState);
    }

    private void OnHealthDied()
    {
        _isDead = true;
        // Выключение оружия прерывает текущую атаку (у меча гаснет зона атаки, приходит AttackEnded) и не даёт начать новую.
        _weapon.Enabled = false;
        _shield.Lower();

        Vector3 velocity = Velocity;
        velocity.X = 0f;
        velocity.Z = 0f;
        Velocity = velocity;

        _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
        _animationTree.Set(BlockHitRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
        _animationTree.Set(LifeRequestParam, LifeDeadState);

        EmitSignalDied();
    }
}
