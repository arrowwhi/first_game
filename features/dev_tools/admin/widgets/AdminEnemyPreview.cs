using Godot;

namespace Game.DevTools;

/// <summary>
/// Превью врага в админке: 3D-модель в своём <see cref="SubViewport"/> (свой мир, свет и камера), медленно
/// поворачивается и играет клип покоя. Модель — узел <c>Model</c> сцены врага без ИИ и физики: его достаёт экран
/// (<see cref="DataAdminScreen"/>) и отдаёт сюда. Виджет только показывает.
/// </summary>
public partial class AdminEnemyPreview : VBoxContainer
{
    [Export] private Node3D _holder = null!;
    [Export] private Camera3D _camera = null!;
    [Export] private Label _caption = null!;

    /// <summary>Скорость поворота модели, рад/с.</summary>
    [Export] private float _turnSpeed = 0.6f;

    private Node3D? _model;

    /// <summary>Имя показанной модели; пусто — модели нет. Для проверок скриптом.</summary>
    public string ModelName => _model?.Name ?? "";

    /// <summary>Клип, который играет модель; пусто — не играет. Для проверок скриптом.</summary>
    public string PlayingClip { get; private set; } = "";

    /// <summary>Показывает модель (виджет становится её владельцем) или только подпись, если модели нет.</summary>
    public void ShowModel(Node3D? model, string caption)
    {
        if (_model != null)
        {
            _holder.RemoveChild(_model);
            _model.QueueFree();
        }

        _model = model;
        PlayingClip = "";
        _caption.Text = caption;
        _holder.Rotation = Vector3.Zero;
        if (model == null)
            return;

        _holder.AddChild(model);
        FrameCamera(model);
        PlayIdle(model);
    }

    public override void _Process(double delta)
    {
        if (_model != null)
            _holder.RotateY((float)delta * _turnSpeed);
    }

    // Камера смотрит на середину модели с расстояния по её высоте: босс крупнее мелкого скелета.
    private void FrameCamera(Node3D model)
    {
        Aabb box = default;
        bool first = true;
        foreach (Node node in model.FindChildren("*", nameof(VisualInstance3D), true, false))
        {
            if (node is not VisualInstance3D visual)
                continue;
            Aabb part = visual.GlobalTransform * visual.GetAabb();
            box = first ? part : box.Merge(part);
            first = false;
        }

        // Расстояние — чтобы большая сторона модели заняла около 80% высоты кадра (fov камеры — по вертикали).
        float size = first ? 2f : Mathf.Max(Mathf.Max(box.Size.Y, Mathf.Max(box.Size.X, box.Size.Z)), 1f);
        Vector3 center = first ? new Vector3(0, 1f, 0) : box.GetCenter();
        float distance = size * 0.5f / 0.8f / Mathf.Tan(Mathf.DegToRad(_camera.Fov * 0.5f)) + size * 0.5f;
        _camera.Position = center + new Vector3(0, size * 0.1f, distance);
        _camera.LookAt(center);
    }

    // Клип покоя, если у модели есть AnimationPlayer: первый клип с «Idle» в имени.
    private void PlayIdle(Node3D model)
    {
        foreach (Node node in model.FindChildren("*", nameof(AnimationPlayer), true, false))
        {
            if (node is not AnimationPlayer player)
                continue;
            foreach (string clip in player.GetAnimationList())
            {
                if (!clip.Contains("Idle"))
                    continue;
                player.Play(clip);
                PlayingClip = clip;
                return;
            }
        }
    }
}
