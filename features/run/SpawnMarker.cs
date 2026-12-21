using Godot;

namespace Game.Run;

/// <summary>
/// Подсветка места появления врага: светящийся круг на полу, который пульсирует размером, прозрачностью
/// и светом. Ничего не знает о волнах: его создаёт и удаляет WaveSpawner.
/// </summary>
public partial class SpawnMarker : Node3D
{
    /// <summary>Круг на полу.</summary>
    [Export] private GeometryInstance3D _disc = null!;

    /// <summary>Яркое кольцо по краю круга.</summary>
    [Export] private GeometryInstance3D _ring = null!;

    /// <summary>Свет на пол вокруг круга. Можно не задавать.</summary>
    [Export] private OmniLight3D? _light;

    /// <summary>Сколько пульсов в секунду.</summary>
    [Export] private float _pulseFrequency = 2.5f;

    /// <summary>Размер в нижней и верхней точке пульса, доля от размера сцены.</summary>
    [Export] private float _minScale = 0.85f;
    [Export] private float _maxScale = 1.1f;

    /// <summary>Прозрачность мешей в нижней и верхней точке пульса (0 — непрозрачно, 1 — не видно).</summary>
    [Export] private float _maxTransparency = 0.6f;
    [Export] private float _minTransparency = 0.1f;

    /// <summary>Множитель прозрачности кольца относительно круга: меньше 1 — кольцо ярче круга.</summary>
    [Export] private float _ringTransparencyScale = 0.5f;

    /// <summary>Яркость света в нижней и верхней точке пульса.</summary>
    [Export] private float _minLightEnergy = 0.5f;
    [Export] private float _maxLightEnergy = 2.5f;

    private float _time;

    public override void _Ready()
    {
        Apply(0f);
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        // Синус от 0 до 1: 0 — нижняя точка пульса, 1 — верхняя. Mathf.Tau — 2π.
        float pulse = 0.5f + 0.5f * Mathf.Sin(_time * _pulseFrequency * Mathf.Tau);
        Apply(pulse);
    }

    private void Apply(float pulse)
    {
        float scale = Mathf.Lerp(_minScale, _maxScale, pulse);
        Scale = new Vector3(scale, 1f, scale);

        // Transparency — свойство экземпляра меша, а не материала: материал общий для всех маркеров
        // (как один shared_ptr), а пульсируют они вразнобой.
        float transparency = Mathf.Lerp(_maxTransparency, _minTransparency, pulse);
        _disc.Transparency = transparency;
        _ring.Transparency = transparency * _ringTransparencyScale;

        if (_light != null)
            _light.LightEnergy = Mathf.Lerp(_minLightEnergy, _maxLightEnergy, pulse);
    }
}
