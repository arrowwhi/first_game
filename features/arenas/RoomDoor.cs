using Game.Shared;
using Godot;

namespace Game.Arenas;

/// <summary>
/// Гнездо двери в середине стены комнаты (PLAN.md, шаг 14, «Правила комнат»). Три состояния: глухая стена (двери
/// на этой стороне нет), закрытая дверь и открытая дверь. Глухая стена и закрытая дверь не пускают никого,
/// открытая пропускает героя в проём, а зона проёма сообщает, что герой вошёл (<see cref="HeroEntered"/>).
/// </summary>
/// <remarks>
/// <para>
/// Местная система гнезда: начало — на средней линии стены, проём вдоль X, −Z смотрит наружу из комнаты, +Z — внутрь.
/// Комната ставит гнёзда поворотом вокруг Y, поэтому одна сцена двери годится для всех четырёх сторон.
/// </para>
/// <para>
/// Форма заслонки (<c>disabled</c>) и <c>monitoring</c> зоны меняются только через <c>SetDeferred</c>
/// (PLAN.md, «Правила смены комнаты», правило 3): двери открываются и из обработчика физики, когда умирает последний
/// враг, а менять физическое состояние посреди её шага Godot не даёт. Видимость мешей меняется сразу.
/// </para>
/// <para>
/// Зона ловит героя только в состоянии «открыта». Она заходит на метр внутрь комнаты, поэтому герой, который стоит
/// вплотную к закрытой двери, уже в ней: такой герой уходит сразу после открытия. Проверка идёт опросом
/// пересечений в каждом кадре физики, а не только сигналом <c>body_entered</c>: так случай «герой уже стоял в зоне,
/// когда она включилась» не зависит от того, шлёт ли движок вход для тела, которое было там до включения.
/// </para>
/// <para>
/// Вид трёх состояний — узлы <c>WallMesh</c>, <c>DoorMesh</c> и <c>OpenMesh</c>, у каждого высокий и низкий вариант
/// (<see cref="Low"/>). Низкий вариант нужен южному гнезду: камера смотрит с юга, и высокая стена у южной двери
/// закрыла бы героя. Вид столкновений не имеет: двери держат заслонка и коробки стен комнаты.
/// </para>
/// <para>
/// Героя дверь видит телом на слое hero (маска зоны — только этот слой), классов героя не знает: фича arenas
/// в порядке фич левее player.
/// </para>
/// </remarks>
public partial class RoomDoor : Node3D
{
    /// <summary>Состояние гнезда. Числа явные: их видят сценарии GDScript.</summary>
    public enum DoorState
    {
        /// <summary>Двери на этой стороне нет: глухая стена.</summary>
        Wall = 0,

        /// <summary>Дверь есть, закрыта.</summary>
        Closed = 1,

        /// <summary>Дверь открыта: проём свободен, зона ловит героя.</summary>
        Open = 2,
    }

    /// <summary>
    /// Герой вошёл в зону открытой двери. Приходит один раз на открытие, из кадра физики двери:
    /// подписчик не меняет мир прямо в обработчике, а откладывает смену комнаты на свой кадр физики.
    /// </summary>
    [Signal] public delegate void HeroEnteredEventHandler();

    /// <summary>Заслонка проёма: тело на слое world. Включено у стены и закрытой двери.</summary>
    [Export] private CollisionShape3D _blockerShape = null!;

    /// <summary>Вид глухой стены.</summary>
    [Export] private Node3D _wallMesh = null!;

    /// <summary>Вид закрытой двери.</summary>
    [Export] private Node3D _doorMesh = null!;

    /// <summary>Вид открытой двери: свободный проём и метка на полу. Не задан — у открытой двери не видно ничего.</summary>
    [Export] private Node3D? _openMesh;

    /// <summary>Высокий вариант вида всех трёх состояний: виден, если <see cref="Low"/> выключен.</summary>
    [Export] private Godot.Collections.Array<Node3D> _highParts = new();

    /// <summary>Низкий вариант вида всех трёх состояний: виден, если <see cref="Low"/> включён.</summary>
    [Export] private Godot.Collections.Array<Node3D> _lowParts = new();

    private bool _low;

    /// <summary>Зона проёма; маска — слой hero.</summary>
    [Export] private Area3D _zone = null!;

    // Вход уже сообщён за это открытие: второй раз не шлём, пока дверь снова не откроют.
    private bool _entered;

    /// <summary>Текущее состояние.</summary>
    public DoorState State { get; private set; } = DoorState.Closed;

    /// <summary>Текущее состояние числом <see cref="DoorState"/>: 0 — стена, 1 — закрыта, 2 — открыта. Для GDScript.</summary>
    public int StateId => (int)State;

    /// <summary>Дверь открыта.</summary>
    public bool IsOpen => State == DoorState.Open;

    /// <summary>Зона проёма: для проверок (форма, маска, <c>monitoring</c>).</summary>
    public Area3D Zone => _zone;

    /// <summary>Форма заслонки проёма: для проверок (<c>disabled</c>).</summary>
    public CollisionShape3D BlockerShape => _blockerShape;

    /// <summary>
    /// Низкое гнездо: вид всех состояний не выше балюстрады (около 1,4 м), чтобы не закрывать героя от камеры.
    /// Так стоит южное гнездо базовой комнаты. Заслонка и зона от этого не меняются.
    /// </summary>
    [Export]
    public bool Low
    {
        get => _low;
        set
        {
            _low = value;
            // Во время загрузки сцены свойства ставятся раньше _Ready: тогда вид поставит _Ready.
            if (IsNodeReady())
                ApplyHeight();
        }
    }

    public override void _Ready()
    {
        // Состояние из сцены не читается: в сцене всё включено (так печётся сетка — с закрытым проёмом),
        // а состояние ставит комната в Configure. До него дверь закрыта.
        // Зона никого не выставляет и ищет только героя: слой и маска из констант, а не из сцены.
        _zone.CollisionLayer = 0;
        _zone.CollisionMask = Layers.Hero;
        _zone.Monitorable = false;
        ApplyHeight();
        Apply(State);
    }

    /// <summary>Глухая стена: двери на этой стороне нет.</summary>
    public void MakeWall() => Apply(DoorState.Wall);

    /// <summary>Закрывает дверь. У стены вызов делает из неё закрытую дверь.</summary>
    public void Close() => Apply(DoorState.Closed);

    /// <summary>Открывает дверь: заслонка убирается, зона начинает ловить героя.</summary>
    public void Open() => Apply(DoorState.Open);

    public override void _PhysicsProcess(double delta)
    {
        if (State != DoorState.Open || _entered || !_zone.Monitoring)
            return;

        // Маска зоны — только слой hero, поэтому любое тело в ней — герой.
        if (_zone.HasOverlappingBodies())
        {
            _entered = true;
            EmitSignalHeroEntered();
        }
    }

    private void Apply(DoorState state)
    {
        State = state;
        _entered = false;
        bool open = state == DoorState.Open;

        _wallMesh.Visible = state == DoorState.Wall;
        _doorMesh.Visible = state == DoorState.Closed;
        if (_openMesh != null)
            _openMesh.Visible = open;
        // SetDeferred — присвоить свойство в конце кадра, когда физика уже не считает шаг
        // (в C++ — поставить присваивание в очередь главного цикла).
        _blockerShape.SetDeferred(CollisionShape3D.PropertyName.Disabled, open);
        _zone.SetDeferred(Area3D.PropertyName.Monitoring, open);
    }

    private void ApplyHeight()
    {
        foreach (Node3D part in _highParts)
            part.Visible = !_low;
        foreach (Node3D part in _lowParts)
            part.Visible = _low;
    }
}
