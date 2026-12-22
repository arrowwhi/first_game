using Game.Core.Items;
using Game.Shared;
using Godot;

namespace Game.Items;

/// <summary>
/// Подбираемый объект на арене: монета, зелье, усиление или предмет (вид — <see cref="Kind"/>). Корень сцен
/// <c>features/items/pickups/*.tscn</c>.
/// <para>
/// Сам ничего не применяет и героя не знает: зона на слое <c>pickup</c> с маской <c>hero</c> при входе тела героя
/// шлёт наверх сигнал <see cref="Touched"/>. Решает и применяет <see cref="LootController"/>: подобрал — удаляет объект,
/// отказал (рюкзак полон, здоровье полное) — объект остаётся лежать.
/// </para>
/// Монета может лететь к цели (<see cref="Attract"/>): цель — любой <c>Node3D</c>, не обязательно герой.
/// </summary>
public partial class Pickup : Area3D
{
    /// <summary>Тело героя вошло в зону. Аргумент — сам объект: один обработчик на все объекты.</summary>
    [Signal] public delegate void TouchedEventHandler(Pickup pickup);

    /// <summary>Вид объекта. Задан в сцене; в .tscn хранится числом (<see cref="PickupKind"/>).</summary>
    [Export] public PickupKind Kind { get; set; } = PickupKind.Coin;

    /// <summary>Модель, которая медленно вращается и покачивается. Можно не задавать.</summary>
    [Export] private Node3D? _visual;

    /// <summary>Что перекрашивается по варианту (<see cref="Variant"/>): луч и кольцо предмета, кристалл усиления.</summary>
    [Export] private Godot.Collections.Array<GeometryInstance3D> _tinted = new();

    /// <summary>Материал каждого варианта по номеру: у предмета — по редкости, у усиления — по виду.</summary>
    [Export] private Godot.Collections.Array<Material> _variantMaterials = new();

    // Оформление, не игровые числа: как быстро крутится и насколько покачивается модель.
    [Export] private float _spinDegreesPerSecond = 90f;
    [Export] private float _bobHeight = 0.08f;
    [Export] private float _bobSpeed = 3f;

    private Node3D? _attractTarget;
    private float _attractRadius;
    private float _attractSpeed;

    // Сколько секунд ещё лежать; 0 и меньше при _hasLifetime == false — лежит всегда.
    private float _lifeLeft;
    private bool _hasLifetime;

    private float _visualBaseY;
    private double _time;

    /// <summary>Золото монеты. У остальных видов 0.</summary>
    public int Gold { get; private set; }

    /// <summary>Вид усиления. Имеет смысл только у <see cref="PickupKind.Buff"/>.</summary>
    public BuffKind Buff { get; private set; } = BuffKind.DoubleDamage;

    /// <summary>Предмет. Не <c>null</c> только у <see cref="PickupKind.Item"/>.</summary>
    // Обычный объект C#, не Variant: Godot его не видит, сигналом он не передаётся (сигнал несёт сам Pickup).
    public ItemInstance? Item { get; private set; }

    /// <summary>Id базы предмета; пусто — не предмет. Для проверок скриптом: GDScript не видит <see cref="ItemInstance"/>.</summary>
    public string ItemBaseId => Item?.Base.Id ?? "";

    /// <summary>Id именного предмета; пусто — не предмет или обычный предмет. Для проверок скриптом.</summary>
    public string ItemNamedId => Item?.NamedId ?? "";

    /// <summary>Число редкости предмета (<see cref="Rarity"/>); 0 — не предмет. Для проверок скриптом.</summary>
    public int ItemRarity => Item != null ? (int)Item.Rarity : 0;

    /// <summary>Номер варианта оформления: какой материал из <c>_variantMaterials</c> надет; −1 — свой материал сцены.</summary>
    public int Variant { get; private set; } = -1;

    /// <summary>Летит ли объект сейчас к цели (цель задана и ближе радиуса притяжения).</summary>
    public bool IsFlying { get; private set; }

    public void SetGold(int gold) => Gold = gold;

    /// <summary>Вид усиления и вариант оформления (обычно номер вида).</summary>
    public void SetBuff(BuffKind kind, int variant)
    {
        Buff = kind;
        SetVariant(variant);
    }

    /// <summary>Предмет и вариант оформления (обычно номер редкости).</summary>
    public void SetItem(ItemInstance item, int variant)
    {
        Item = item;
        SetVariant(variant);
    }

    /// <summary>
    /// Притяжение: ближе <paramref name="radius"/> метров (по горизонтали) объект летит к цели со скоростью
    /// <paramref name="speed"/> м/с. <c>null</c> — не притягивается.
    /// </summary>
    public void Attract(Node3D? target, float radius, float speed)
    {
        _attractTarget = target;
        _attractRadius = radius;
        _attractSpeed = speed;
        if (target == null)
            IsFlying = false;
    }

    /// <summary>Сколько секунд лежать до исчезновения; 0 и меньше — не исчезает.</summary>
    public void SetLifetime(float seconds)
    {
        _hasLifetime = seconds > 0f;
        _lifeLeft = seconds;
    }

    /// <summary>Касается ли объект сейчас тела героя: для повторной попытки подбора без нового входа.</summary>
    public bool IsTouched => Monitoring && HasOverlappingBodies();

    public override void _Ready()
    {
        // Слой «кто я» — pickup, маска «кого ищу» — hero (CLAUDE.md, «Имена», правило 9).
        CollisionLayer = Layers.Pickup;
        CollisionMask = Layers.Hero;
        Monitoring = true;
        // Другим зонам этот объект искать незачем.
        Monitorable = false;

        if (_visual != null)
            _visualBaseY = _visual.Position.Y;

        // Подписка на собственный сигнал: источник и подписчик — один объект, отписка не нужна.
        BodyEntered += OnBodyEntered;
    }

    public override void _Process(double delta)
    {
        if (_visual == null)
            return;

        _time += delta;
        _visual.RotateY(Mathf.DegToRad(_spinDegreesPerSecond) * (float)delta);
        Vector3 position = _visual.Position;
        position.Y = _visualBaseY + _bobHeight * Mathf.Sin((float)_time * _bobSpeed);
        _visual.Position = position;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_hasLifetime)
        {
            _lifeLeft -= (float)delta;
            if (_lifeLeft <= 0f)
            {
                QueueFree();
                return;
            }
        }

        // IsInstanceValid — цель могла быть удалена (как проверка висячего указателя, которой в C++ нет).
        if (_attractTarget == null || !IsInstanceValid(_attractTarget) || !_attractTarget.IsInsideTree())
        {
            IsFlying = false;
            return;
        }

        // Летим по горизонтали: высота объекта не меняется, капсула героя и так закрывает её по вертикали.
        Vector3 offset = _attractTarget.GlobalPosition - GlobalPosition;
        offset.Y = 0f;
        float distance = offset.Length();
        IsFlying = distance <= _attractRadius && distance > 0.001f;
        if (!IsFlying)
            return;

        float step = Mathf.Min(_attractSpeed * (float)delta, distance);
        GlobalPosition += offset / distance * step;
    }

    private void SetVariant(int variant)
    {
        Variant = variant;
        if (variant < 0 || variant >= _variantMaterials.Count)
            return;

        foreach (GeometryInstance3D geometry in _tinted)
            geometry.MaterialOverride = _variantMaterials[variant];
    }

    private void OnBodyEntered(Node3D body)
    {
        EmitSignalTouched(this);
    }
}
