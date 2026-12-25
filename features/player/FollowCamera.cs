using Godot;

namespace Game.Player;

/// <summary>
/// Камера под фиксированным углом, плавно едет за целью и не вращается.
/// Шаг 12: тряска (<see cref="AddShake"/>) — только в отрисовке. Узел камеры не сдвигается, сдвигается картинка:
/// поэтому луч прицела (ProjectRayOrigin/Normal), стрелки за кадром и все проекции считаются от спокойной камеры.
/// Кто и когда трясёт, камера не решает: её зовут снаружи (отклик на попадание в HUD).
/// Шаг 14: <see cref="SnapToTarget"/> ставит камеру на цель без доезда (переход между комнатами).
/// </summary>
public partial class FollowCamera : Camera3D
{
    [Export] private Node3D _target = null!;

    /// <summary>Наклон вниз от горизонта, градусы.</summary>
    [Export] private float _pitchDegrees = 55f;

    /// <summary>Расстояние от камеры до цели вдоль луча взгляда, м.</summary>
    [Export] private float _distance = 14f;

    /// <summary>Скорость догоняния цели, 1/с. Больше — жёстче.</summary>
    [Export] private float _followSmoothing = 8f;

    // ---------- Тряска (шаг 12) ----------

    /// <summary>Сдвиг картинки при силе тряски 1, м: вбок и вверх-вниз в плоскости экрана.</summary>
    [Export] private float _shakeMaxOffset = 0.3f;

    /// <summary>Наклон картинки вокруг оси взгляда при силе тряски 1, градусы.</summary>
    [Export] private float _shakeMaxRollDegrees = 1f;

    /// <summary>Потолок силы тряски: сколько ни зови AddShake, больше не станет.</summary>
    [Export] private float _shakeMaxTrauma = 1f;

    /// <summary>Скорость затухания силы, единиц в секунду: сила 1 гаснет за 1/значение секунд.</summary>
    [Export] private float _shakeDecay = 1.8f;

    /// <summary>Частота дрожания, Гц.</summary>
    [Export] private float _shakeFrequency = 18f;

    private bool _shakeEnabled = true;
    private float _trauma;
    private float _shakeTime;
    // Картинка сейчас сдвинута: когда сила дойдёт до нуля, вернуть её на место.
    private bool _shakeApplied;

    /// <summary>
    /// Тряска включена. Выключение сразу гасит идущую тряску. Переключатель для настроек (галочка «Тряска камеры»).
    /// </summary>
    // Свойство с телом сеттера: в C++ — пара методов get/set, где set кроме записи ещё и гасит тряску.
    [Export]
    public bool ShakeEnabled
    {
        get => _shakeEnabled;
        set
        {
            _shakeEnabled = value;
            if (!value)
                StopShake();
        }
    }

    /// <summary>Текущая сила тряски, от 0 до потолка. Сдвиг картинки растёт как квадрат силы.</summary>
    public float Trauma => _trauma;

    /// <summary>На сколько сейчас сдвинута картинка в мире, м. Ноль — тряски нет. Для проверок.</summary>
    public Vector3 ShakeOffset { get; private set; }

    public override void _Ready()
    {
        RotationDegrees = new Vector3(-_pitchDegrees, 0f, 0f);
        GlobalPosition = DesiredPosition();
    }

    // Двигаем в физическом кадре, как и героя: иначе при частоте экрана выше 60 Гц герой дрожит относительно камеры.
    // Камера стоит в дереве после героя и обрабатывается после него.
    public override void _PhysicsProcess(double delta)
    {
        float weight = 1f - Mathf.Exp(-_followSmoothing * (float)delta);
        GlobalPosition = GlobalPosition.Lerp(DesiredPosition(), weight);
    }

    /// <summary>
    /// Шаг 14: ставит камеру на цель сразу, без плавного доезда: после переноса героя в другую комнату камера не едет
    /// к нему через весь уровень. Дальше камера следует за целью как обычно. Тряска не сбрасывается: если она шла,
    /// продолжается с той же силой (сдвиг картинки считается от нового места в ближайшем обычном кадре).
    /// Цели нет или она удалена — ничего не делает.
    /// </summary>
    public void SnapToTarget()
    {
        // IsInstanceValid — цель могла быть удалена движком (проверка висячего указателя, которой в C++ нет).
        if (_target == null || !IsInstanceValid(_target))
            return;
        GlobalPosition = DesiredPosition();
        // При включённой интерполяции физики картинка иначе доехала бы от прежнего места за один кадр; без неё — ничего.
        ResetPhysicsInterpolation();
    }

    /// <summary>
    /// Добавляет тряску силой <paramref name="strength"/>. Силы складываются, но не выше потолка (_shakeMaxTrauma),
    /// и гаснут до нуля сами. Не положительная сила и выключенная тряска ничего не делают.
    /// </summary>
    public void AddShake(float strength)
    {
        if (!_shakeEnabled || strength <= 0f)
            return;
        _trauma = Mathf.Min(_trauma + strength, Mathf.Max(_shakeMaxTrauma, 0f));
    }

    /// <summary>Гасит тряску сразу и возвращает картинку на место.</summary>
    public void StopShake()
    {
        _trauma = 0f;
        ResetRenderTransform();
    }

    // Картинка — туда, где стоит узел; сила тряски не меняется.
    private void ResetRenderTransform()
    {
        ShakeOffset = Vector3.Zero;
        if (_shakeApplied && IsInsideTree())
            RenderingServer.CameraSetTransform(GetCameraRid(), GetCameraTransform());
        _shakeApplied = false;
    }

    // Тряска в обычном кадре, после физики: узел камеры в этом кадре уже не двигается, и его собственная запись
    // положения в сервер отрисовки (при сдвиге узла) не перетрёт сдвинутую здесь.
    public override void _Process(double delta)
    {
        if (_trauma <= 0f && !_shakeApplied)
            return;

        float dt = (float)delta;
        _trauma = Mathf.Max(_trauma - _shakeDecay * dt, 0f);
        _shakeTime += dt;

        if (_trauma <= 0f)
        {
            StopShake();
            return;
        }

        // Квадрат силы: слабые удары трясут едва заметно, сильные — заметно, и затухание мягкое.
        float amount = _trauma * _trauma;
        Transform3D view = GetCameraTransform();
        Vector3 offset = (view.Basis.X * Wave(0) + view.Basis.Y * Wave(1)) * (_shakeMaxOffset * amount);
        float roll = Mathf.DegToRad(_shakeMaxRollDegrees * amount * Wave(2));

        view.Origin += offset;
        // Наклон вокруг своей оси взгляда (локальная Z): умножение справа поворачивает в осях камеры.
        view.Basis *= new Basis(Vector3.Back, roll);

        // Сдвигаем только то, что видит сервер отрисовки. Сам узел (и GetCameraTransform) остаётся на месте:
        // ProjectRayOrigin/Normal, UnprojectPosition и прицел героя от тряски не зависят.
        RenderingServer.CameraSetTransform(GetCameraRid(), view);
        ShakeOffset = offset;
        _shakeApplied = true;
    }

    public override void _Notification(int what)
    {
        // Пауза дерева останавливает _Process: сила не гаснет, а сдвинутая картинка застыла бы. Возвращаем картинку
        // на место, силу оставляем: после снятия паузы _Process продолжит тряску с того же места.
        if (what == NotificationPaused)
            ResetRenderTransform();
    }

    // Гладкая «случайная» волна от −1 до 1: сумма двух синусов с несоизмеримыми частотами, своя фаза на канал.
    private float Wave(int channel)
    {
        float t = _shakeTime * _shakeFrequency * Mathf.Tau;
        float phase = channel * 2.17f;
        return 0.6f * Mathf.Sin(t + phase) + 0.4f * Mathf.Sin(t * 1.73f + phase * 3.1f);
    }

    private Vector3 DesiredPosition()
    {
        // Камера смотрит вдоль своей −Z; отходим от цели назад (+Z) и вверх.
        float pitch = Mathf.DegToRad(_pitchDegrees);
        var offset = new Vector3(0f, Mathf.Sin(pitch), Mathf.Cos(pitch)) * _distance;
        return _target.GlobalPosition + offset;
    }
}
