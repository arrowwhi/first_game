using System.Collections.Generic;
using Godot;

namespace Game.Hud;

/// <summary>
/// Виджет HUD: стрелки на краю экрана, указывающие на цели за кадром. Только показывает:
/// список целей и камеру ему каждый кадр передаёт презентер (HudRoot), ссылки на цели виджет не хранит.
/// Узел растянут на весь экран и щелчков не ловит (mouse_filter = Ignore).
/// </summary>
public partial class OffscreenArrows : Control
{
    /// <summary>На сколько метров выше начала координат цели берётся точка прицела: примерно середина тела.</summary>
    [Export] private float _targetHeight = 1f;

    /// <summary>Отступ острия стрелки от левого, правого и нижнего края экрана, px.</summary>
    [Export] private float _edgeMargin = 36f;

    /// <summary>Отступ от верхнего края, px: больше, чтобы стрелки не ложились на полоску HP и счётчик волны.</summary>
    [Export] private float _topMargin = 76f;

    /// <summary>
    /// Запас кадра, px: цель считается в кадре, только если её точка дальше этого от края.
    /// Враг, от которого виден лишь краешек, всё ещё получает стрелку.
    /// </summary>
    [Export] private float _onScreenInset = 8f;

    /// <summary>Длина стрелки от основания до острия, px.</summary>
    [Export] private float _arrowLength = 32f;

    /// <summary>Ширина основания стрелки, px.</summary>
    [Export] private float _arrowWidth = 28f;

    [Export] private Color _color = new(1f, 0.35f, 0.2f, 0.95f);
    [Export] private Color _outlineColor = new(0f, 0f, 0f, 0.9f);
    [Export] private float _outlineWidth = 2f;

    // Стрелка — точка острия на краю экрана и направление из центра экрана к цели.
    // record struct — значимый тип с полями и сравнением «из коробки», как простая struct в C++.
    private readonly record struct Arrow(Vector2 Tip, Vector2 Direction);

    private readonly List<Arrow> _arrows = new();

    /// <summary>Сколько стрелок нарисовано сейчас. Для проверок скриптом.</summary>
    public int VisibleArrowCount => _arrows.Count;

    /// <summary>
    /// Пересчитывает стрелки для целей этого кадра. Цели в кадре стрелок не получают.
    /// Без камеры стрелок нет. Список только читается и не запоминается.
    /// </summary>
    public void ShowTargets(IReadOnlyList<Node3D> targets, Camera3D? camera)
    {
        _arrows.Clear();

        if (camera != null)
        {
            // Узел растянут на весь экран, поэтому его локальные координаты совпадают с экранными.
            Vector2 size = Size;
            Vector2 center = size / 2f;
            var visible = new Rect2(Vector2.Zero, size).Grow(-_onScreenInset);

            foreach (Node3D target in targets)
            {
                // Вне дерева у узла нет мировой позиции. Удалённых узлов по контракту списка нет,
                // но виджет не знает, откуда список, и проверяет сам.
                if (!IsInstanceValid(target) || !target.IsInsideTree())
                    continue;

                Vector3 world = target.GlobalPosition + Vector3.Up * _targetHeight;
                Vector2 screen = camera.UnprojectPosition(world);

                // Точка позади камеры проецируется зеркально через центр экрана (делитель перспективы
                // отрицательный), поэтому её направление разворачиваем. Такая цель всегда за кадром.
                bool behind = camera.IsPositionBehind(world);
                if (!behind && visible.HasPoint(screen))
                    continue;

                Vector2 direction = behind ? center - screen : screen - center;
                // Цель ровно на оси камеры позади неё: направления нет, показываем вниз (к зрителю).
                direction = direction.LengthSquared() > 1e-6f ? direction.Normalized() : Vector2.Down;

                _arrows.Add(new Arrow(EdgePoint(center, direction), direction));
            }
        }

        // _Draw вызывается движком не каждый кадр, а только по запросу: просим перерисовку.
        QueueRedraw();
    }

    /// <summary>Убирает все стрелки.</summary>
    public void Clear()
    {
        if (_arrows.Count == 0)
            return;

        _arrows.Clear();
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (Arrow arrow in _arrows)
        {
            Vector2 baseCenter = arrow.Tip - arrow.Direction * _arrowLength;
            Vector2 side = arrow.Direction.Orthogonal() * (_arrowWidth / 2f);

            // Треугольник: остриё на краю экрана, основание ближе к центру.
            Vector2[] points = { arrow.Tip, baseCenter + side, baseCenter - side };
            DrawColoredPolygon(points, _color);
            // Контур: первая точка повторена в конце, чтобы ломаная замкнулась.
            DrawPolyline(new[] { points[0], points[1], points[2], points[0] }, _outlineColor, _outlineWidth, antialiased: true);
        }
    }

    // Точка, где луч из центра экрана по направлению direction выходит из прямоугольника стрелок:
    // экран без отступов _edgeMargin по бокам и снизу и _topMargin сверху.
    private Vector2 EdgePoint(Vector2 center, Vector2 direction)
    {
        Vector2 size = center * 2f;
        float left = _edgeMargin;
        float right = size.X - _edgeMargin;
        float top = _topMargin;
        float bottom = size.Y - _edgeMargin;

        // По каждой оси — сколько шагов direction до той стороны, куда он смотрит; берём ближнюю сторону.
        float tx = float.PositiveInfinity;
        if (direction.X > 1e-6f)
            tx = (right - center.X) / direction.X;
        else if (direction.X < -1e-6f)
            tx = (left - center.X) / direction.X;

        float ty = float.PositiveInfinity;
        if (direction.Y > 1e-6f)
            ty = (bottom - center.Y) / direction.Y;
        else if (direction.Y < -1e-6f)
            ty = (top - center.Y) / direction.Y;

        return center + direction * Mathf.Max(Mathf.Min(tx, ty), 0f);
    }
}
