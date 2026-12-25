using System.Collections.Generic;
using Godot;

namespace Game.Hud;

/// <summary>
/// Виджет HUD: стрелки на краю экрана, указывающие на цели за кадром. Только показывает:
/// список целей и камеру ему каждый кадр передаёт презентер (HudRoot), ссылки на цели виджет не хранит.
/// Узел растянут на весь экран и щелчков не ловит (mouse_filter = Ignore).
/// Шаг 14: в HUD два экземпляра — стрелки на врагов (красные треугольники) и стрелки к открытым выходам комнаты
/// (зелёные стрелки с древком, <see cref="ArrowShape.Shafted"/>). Вид задаётся экспортами экземпляра в hud_root.tscn.
/// Экземпляр с <c>_markOnScreen</c> над целью в кадре рисует маленькую стрелку вниз (маркер двери).
/// </summary>
public partial class OffscreenArrows : Control
{
    /// <summary>Форма стрелки. Числа хранятся в .tscn: не переставлять.</summary>
    public enum ArrowShape
    {
        /// <summary>Треугольник: стрелки на врагов.</summary>
        Triangle = 0,
        /// <summary>Треугольник с древком: стрелки к выходам комнаты.</summary>
        Shafted = 1,
    }

    [Export] private ArrowShape _shape = ArrowShape.Triangle;

    /// <summary>Рисовать ли над целью в кадре маркер — маленькую стрелку остриём вниз.</summary>
    [Export] private bool _markOnScreen;

    /// <summary>На сколько метров выше начала координат цели стоит остриё маркера.</summary>
    [Export] private float _markerHeight = 3.2f;

    /// <summary>Длина древка стрелки формы <see cref="ArrowShape.Shafted"/>, px.</summary>
    [Export] private float _shaftLength = 18f;

    /// <summary>Ширина древка, px.</summary>
    [Export] private float _shaftWidth = 10f;

    /// <summary>Во сколько раз маркер меньше стрелки у края.</summary>
    [Export] private float _markerScale = 0.7f;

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
    // Острия маркеров над целями в кадре (только при _markOnScreen).
    private readonly List<Vector2> _markers = new();

    /// <summary>Сколько стрелок нарисовано сейчас. Для проверок скриптом.</summary>
    public int VisibleArrowCount => _arrows.Count;

    /// <summary>Сколько маркеров над целями в кадре нарисовано сейчас. Для проверок скриптом.</summary>
    public int VisibleMarkerCount => _markers.Count;

    /// <summary>Направления стрелок (из центра экрана к цели, единичные) в порядке целей. Копия, для проверок скриптом.</summary>
    public Godot.Collections.Array<Vector2> ArrowDirections
    {
        get
        {
            var res = new Godot.Collections.Array<Vector2>();
            foreach (Arrow arrow in _arrows)
                res.Add(arrow.Direction);
            return res;
        }
    }

    /// <summary>Острия маркеров в координатах холста. Копия, для проверок скриптом.</summary>
    public Godot.Collections.Array<Vector2> MarkerPoints => new(_markers);

    /// <summary>Цвет заливки стрелок: признак, по которому стрелки выходов отличаются от стрелок врагов.</summary>
    public Color ArrowColor => _color;

    /// <summary>Форма стрелок числом <see cref="ArrowShape"/>.</summary>
    public int ShapeId => (int)_shape;

    /// <summary>
    /// Пересчитывает стрелки для целей этого кадра. Цели в кадре стрелок не получают.
    /// Без камеры стрелок нет. Список только читается и не запоминается.
    /// </summary>
    public void ShowTargets(IReadOnlyList<Node3D> targets, Camera3D? camera)
    {
        _arrows.Clear();
        _markers.Clear();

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
                {
                    if (_markOnScreen)
                        AddMarker(target, camera);
                    continue;
                }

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
        if (_arrows.Count == 0 && _markers.Count == 0)
            return;

        _arrows.Clear();
        _markers.Clear();
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (Arrow arrow in _arrows)
            DrawArrow(arrow.Tip, arrow.Direction, 1f);
        // Маркер — та же стрелка остриём вниз, меньше.
        foreach (Vector2 tip in _markers)
            DrawArrow(tip, Vector2.Down, _markerScale);
    }

    // Стрелка остриём в tip, направленная по direction, в масштабе scale.
    private void DrawArrow(Vector2 tip, Vector2 direction, float scale)
    {
        Vector2 baseCenter = tip - direction * (_arrowLength * scale);
        Vector2 side = direction.Orthogonal() * (_arrowWidth * scale / 2f);

        // Треугольник: остриё на краю экрана, основание ближе к центру.
        Vector2[] head = { tip, baseCenter + side, baseCenter - side };
        if (_shape == ArrowShape.Shafted)
        {
            // Древко — прямоугольник от середины основания назад, к центру экрана.
            Vector2 half = direction.Orthogonal() * (_shaftWidth * scale / 2f);
            Vector2 end = baseCenter - direction * (_shaftLength * scale);
            Vector2[] shaft = { baseCenter + half, end + half, end - half, baseCenter - half };
            DrawColoredPolygon(shaft, _color);
            DrawPolyline(new[] { shaft[0], shaft[1], shaft[2], shaft[3] }, _outlineColor, _outlineWidth, antialiased: true);
        }

        DrawColoredPolygon(head, _color);
        // Контур: первая точка повторена в конце, чтобы ломаная замкнулась.
        DrawPolyline(new[] { head[0], head[1], head[2], head[0] }, _outlineColor, _outlineWidth, antialiased: true);
    }

    // Маркер над целью в кадре: остриё на _markerHeight м над её началом координат. Точка над целью может выйти за кадр
    // (цель у верхнего края) — тогда маркер прижимается к прямоугольнику стрелок, чтобы не пропасть.
    private void AddMarker(Node3D target, Camera3D camera)
    {
        Vector3 above = target.GlobalPosition + Vector3.Up * _markerHeight;
        if (camera.IsPositionBehind(above))
            return;

        Vector2 tip = camera.UnprojectPosition(above);
        float top = _topMargin + _arrowLength * _markerScale;
        tip = new Vector2(Mathf.Clamp(tip.X, _edgeMargin, Size.X - _edgeMargin), Mathf.Clamp(tip.Y, top, Size.Y - _edgeMargin));
        _markers.Add(tip);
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
