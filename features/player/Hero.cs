using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Player;

/// <summary>
/// Герой: бег на WASD, поворот к курсору, удар мечом по ЛКМ, смешивание анимаций по скорости.
/// Здоровье в дочернем HealthComponent; на нуле герой умирает и шлёт Died.
/// </summary>
public partial class Hero : CharacterBody3D
{
    [Signal] public delegate void DiedEventHandler();

    [Export] private float _moveSpeed = 6f;

    /// <summary>Во сколько раз падает скорость бега во время замаха.</summary>
    [Export] private float _attackMoveFactor = 0.4f;

    /// <summary>Если курсор ближе к герою, чем это расстояние (м), направление взгляда не меняется.</summary>
    [Export] private float _aimDeadZone = 0.3f;

    /// <summary>Высота плоскости прицела над ногами героя, м. Примерно уровень груди врага.</summary>
    [Export] private float _aimPlaneHeight = 1.2f;

    /// <summary>Скорость сглаживания параметра смешивания анимаций, 1/с. Больше — резче.</summary>
    [Export] private float _blendSmoothing = 10f;

    /// <summary>Множитель скорости клипа удара: клип длиной ~1,07 с должен уложиться в замах оружия.</summary>
    [Export] private float _attackAnimSpeed = 2.1f;

    [Export] private AnimationTree _animationTree = null!;
    [Export] private MeleeWeapon _weapon = null!;
    [Export] private HealthComponent _health = null!;

    private static readonly StringName BlendPositionParam = "parameters/Move/blend_position";
    private static readonly StringName AttackRequestParam = "parameters/Attack/request";
    private static readonly StringName AttackSpeedParam = "parameters/AttackSpeed/scale";
    private static readonly StringName LifeRequestParam = "parameters/Life/transition_request";
    private const string LifeAliveState = "alive";
    private const string LifeDeadState = "dead";

    private Vector2 _blendPosition;
    private bool _isDead;

    /// <summary>Здоровье героя: для полоски HP и всего, что слушает HealthChanged и Died.</summary>
    // Свойство только для чтения через =>: снаружи можно взять компонент, но не подменить ссылку.
    public HealthComponent Health => _health;

    public bool IsDead => _isDead;

    public override void _Ready()
    {
        AddToGroup(Groups.Hero);
        _animationTree.Set(AttackSpeedParam, _attackAnimSpeed);
        // Узел перехода стартует без выбранного состояния и тогда ничего не выводит: выбираем «жив» явно.
        _animationTree.Set(LifeRequestParam, LifeAliveState);

        // Оружие и здоровье — дочерние узлы, живут столько же, сколько герой: отписка не нужна.
        // += на событии C# — подписка, как добавить обработчик в список (в C++ — std::vector<std::function>).
        _weapon.SwingStarted += OnSwingStarted;
        _health.Died += OnHealthDied;
        _health.HealthChanged += OnHealthChanged;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        // Сначала прицел, потом удар: замах уходит туда, куда указывал курсор в кадре нажатия.
        AimAtScreenPoint(GetViewport().GetMousePosition());
        // Удержание ЛКМ бьёт повторно: оружие само откажет, пока идёт замах или задержка.
        if (Input.IsActionPressed(InputActions.Attack))
            TryAttack();
        Move(dt);
        UpdateAnimation(dt);
    }

    /// <summary>Начинает удар оружием. Тот же путь, что и ЛКМ. Возвращает false, если удар не начат.</summary>
    public bool TryAttack()
    {
        if (_isDead)
            return false;

        return _weapon.TryAttack();
    }

    /// <summary>
    /// Поворачивает героя к точке на высоте груди (_aimPlaneHeight над ногами), которая видна под экранной точкой.
    /// Во время замаха и после смерти ничего не делает: удар идёт туда, куда герой смотрел при нажатии.
    /// </summary>
    public void AimAtScreenPoint(Vector2 screenPoint)
    {
        if (_isDead || _weapon.IsSwinging)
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
            return;

        // Перед героя — локальная −Z (соглашение Godot). Поворот на угол a вокруг Y
        // переводит −Z в (−sin a, 0, −cos a), отсюда a = atan2(−x, −z).
        Rotation = new Vector3(0f, Mathf.Atan2(-toPoint.X, -toPoint.Z), 0f);
    }

    private void Move(float dt)
    {
        // GetVector нормирует длину до 1, поэтому по диагонали герой не быстрее.
        // Камера не вращается: «вверх по экрану» — это всегда мировая −Z.
        // Мёртвый герой ввод не читает, но гравитация на него действует.
        Vector2 input = _isDead
            ? Vector2.Zero
            : Input.GetVector(InputActions.MoveLeft, InputActions.MoveRight, InputActions.MoveUp, InputActions.MoveDown);

        float speed = _weapon.IsSwinging ? _moveSpeed * _attackMoveFactor : _moveSpeed;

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
        Vector2 target = _moveSpeed > 0f ? new Vector2(local.X, -local.Z) / _moveSpeed : Vector2.Zero;

        // Экспоненциальное сглаживание: доля пути за кадр не зависит от частоты кадров.
        _blendPosition = _blendPosition.Lerp(target, 1f - Mathf.Exp(-_blendSmoothing * dt));
        _animationTree.Set(BlendPositionParam, _blendPosition);
    }

    private void OnSwingStarted()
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
        _animationTree.Set(LifeRequestParam, LifeAliveState);
    }

    private void OnHealthDied()
    {
        _isDead = true;
        // Выключение оружия прерывает текущий замах (зона атаки гаснет, приходит SwingEnded) и не даёт начать новый.
        _weapon.Enabled = false;

        Vector3 velocity = Velocity;
        velocity.X = 0f;
        velocity.Z = 0f;
        Velocity = velocity;

        _animationTree.Set(AttackRequestParam, (int)AnimationNodeOneShot.OneShotRequest.Abort);
        _animationTree.Set(LifeRequestParam, LifeDeadState);

        EmitSignalDied();
    }
}
