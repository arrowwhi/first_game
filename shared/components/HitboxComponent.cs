using System.Collections.Generic;
using Godot;

namespace Game.Shared;

/// <summary>
/// Зона атаки. Каждое включение бьёт каждую попавшую в неё HurtboxComponent не больше одного раза.
/// Слоя у зоны нет, маску выставляет сцена владельца: Layers.EnemyHurtbox у атак героя, Layers.HeroHurtbox у атак врагов.
/// </summary>
[GlobalClass]
public partial class HitboxComponent : Area3D
{
    [Signal] public delegate void HitLandedEventHandler(HurtboxComponent target);

    [Export] public float Damage { get; set; } = 10f;

    /// <summary>Атакующий: от его позиции считается отброс. Если не задан, берётся позиция самой зоны.</summary>
    // Тип с ? — ссылка, которая может быть null; без ? компилятор предупреждает о null (аналог T* против T& в C++).
    [Export] private Node3D? _origin;

    // HashSet — хеш-множество, как std::unordered_set в C++. Сравнивает узлы по ссылке.
    private readonly HashSet<HurtboxComponent> _alreadyHit = new();

    private bool _active;

    public override void _Ready()
    {
        CollisionLayer = 0;
        // Monitoring и Monitorable нельзя менять, пока движок рассылает сигналы входа и выхода зон, а узел может
        // появиться как раз из такого обработчика (враг или снаряд по сигналу Died). SetDeferred откладывает
        // запись до конца кадра (в C++ — как поставить лямбду в очередь главного цикла).
        SetDeferred(Area3D.PropertyName.Monitorable, false);
        SetDeferred(Area3D.PropertyName.Monitoring, false);

        // Обход пересечений нужен только в первом физическом кадре после Activate, в остальное время выключен.
        SetPhysicsProcess(false);

        // Подписка на собственный сигнал: источник и подписчик живут одинаково, отписка не нужна.
        AreaEntered += OnAreaEntered;
    }

    /// <summary>
    /// Включает зону и забывает, кого уже била. Заденет и зоны, что пересекаются с ней сейчас,
    /// и те, что войдут, пока она включена. Повторный вызов без Deactivate — снова новый удар по всем.
    /// Срабатывание — на ближайшем физическом кадре.
    /// </summary>
    public void Activate()
    {
        _alreadyHit.Clear();
        _active = true;
        SetDeferred(Area3D.PropertyName.Monitoring, true);
        // Если зона уже была включена, движок не пришлёт AreaEntered по тем, кто внутри:
        // их подберёт обход GetOverlappingAreas в следующем физическом кадре.
        SetPhysicsProcess(true);
    }

    /// <summary>Выключает зону. Удары прекращаются сразу, даже до конца кадра.</summary>
    public void Deactivate()
    {
        _active = false;
        SetPhysicsProcess(false);
        SetDeferred(Area3D.PropertyName.Monitoring, false);
    }

    public override void _PhysicsProcess(double delta)
    {
        SetPhysicsProcess(false);
        if (!_active || !Monitoring)
            return;

        // Список пересечений движок обновляет на шаге физики; здесь он отражает прошлый шаг.
        // Свежевключённая зона его ещё не заполнила — её цели придут через AreaEntered.
        foreach (Area3D area in GetOverlappingAreas())
            TryHit(area);
    }

    private void OnAreaEntered(Area3D area) => TryHit(area);

    private void TryHit(Area3D area)
    {
        // Проверка типа с объявлением переменной: как dynamic_cast с проверкой на nullptr в C++.
        if (!_active || area is not HurtboxComponent hurtbox)
            return;

        // Add возвращает false, если элемент уже был: второй удар по той же цели за включение не проходит.
        // Цель считается задетой, даже если урон не прошёл (мёртвая): повторно в это включение её не трогаем.
        if (!_alreadyHit.Add(hurtbox))
            return;

        Vector3 source = _origin?.GlobalPosition ?? GlobalPosition;
        if (hurtbox.TakeHit(Damage, source))
            EmitSignalHitLanded(hurtbox);
    }
}
