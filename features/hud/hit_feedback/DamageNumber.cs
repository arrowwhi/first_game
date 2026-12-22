using Godot;

namespace Game.Hud;

/// <summary>
/// Всплывающая цифра урона или лечения над целью: поднимается, в конце гаснет и удаляет себя сама.
/// Только показывает: текст, цвет и размер ей задаёт презентер отклика (<see cref="HitFeedback"/>) через <see cref="Play"/>.
/// Повторный Play перезапускает её с новым текстом: так презентер переиспользует самую старую надпись сверх предела.
/// </summary>
public partial class DamageNumber : Label3D
{
    /// <summary>Сколько живёт надпись, с.</summary>
    [Export] private float _lifetime = 0.8f;

    /// <summary>На сколько поднимается за жизнь, м.</summary>
    [Export] private float _rise = 1.1f;

    /// <summary>С какой доли жизни надпись начинает гаснуть (0–1).</summary>
    [Export] private float _fadeFrom = 0.55f;

    /// <summary>Во сколько раз надпись крупнее в первый миг («выскакивает»), потом сжимается до обычной.</summary>
    [Export] private float _popScale = 1.4f;

    /// <summary>Сколько длится «выскакивание», с.</summary>
    [Export] private float _popTime = 0.12f;

    private float _age;
    private Vector3 _start;
    private Color _color = Colors.White;
    private Color _outlineColor = Colors.Black;

    /// <summary>Сколько секунд надпись уже показана.</summary>
    public float Age => _age;

    public override void _Ready()
    {
        _outlineColor = OutlineModulate;
    }

    /// <summary>Показывает текст цветом и размером шрифта в точке мира и запускает подъём с начала.</summary>
    public void Play(string text, Color color, int fontSize, Vector3 position)
    {
        Text = text;
        FontSize = fontSize;
        _color = color;
        _start = position;
        _age = 0f;
        GlobalPosition = position;
        Apply(0f);
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= _lifetime)
        {
            QueueFree();
            return;
        }
        Apply(_age);
    }

    private void Apply(float age)
    {
        float t = _lifetime > 0f ? Mathf.Clamp(age / _lifetime, 0f, 1f) : 1f;

        // Подъём с замедлением: быстро вверх в начале, почти стоит в конце.
        float eased = 1f - (1f - t) * (1f - t);
        GlobalPosition = _start + Vector3.Up * (_rise * eased);

        float alpha = t <= _fadeFrom || _fadeFrom >= 1f ? 1f : 1f - (t - _fadeFrom) / (1f - _fadeFrom);
        // with — копия структуры с изменённым полем (в C++ — копия и присваивание одного поля).
        Modulate = _color with { A = _color.A * alpha };
        OutlineModulate = _outlineColor with { A = _outlineColor.A * alpha };

        float pop = _popTime > 0f && age < _popTime ? Mathf.Lerp(_popScale, 1f, age / _popTime) : 1f;
        Scale = Vector3.One * pop;
    }
}
