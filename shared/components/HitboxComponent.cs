using System.Collections.Generic;
using Godot;

namespace Game.Shared;

/// <summary>
/// Зона атаки. Пока включена, бьёт каждую попавшую в неё HurtboxComponent не больше одного раза за включение.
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
        Monitorable = false;
        Monitoring = false;

        // Подписка на собственный сигнал: источник и подписчик живут одинаково, отписка не нужна.
        AreaEntered += OnAreaEntered;
    }

    /// <summary>
    /// Включает зону и забывает, кого уже била. Заденет и зоны, что пересекаются с ней сейчас,
    /// и те, что войдут, пока она включена. Срабатывание — на ближайшем физическом кадре.
    /// </summary>
    public void Activate()
    {
        _alreadyHit.Clear();
        _active = true;
        // Monitoring нельзя менять, пока движок рассылает сигналы входа и выхода зон: Activate может прийти
        // из обработчика такого сигнала. SetDeferred откладывает запись до конца кадра (в C++ — как поставить в очередь).
        SetDeferred(Area3D.PropertyName.Monitoring, true);
    }

    /// <summary>Выключает зону. Удары прекращаются сразу, даже до конца кадра.</summary>
    public void Deactivate()
    {
        _active = false;
        SetDeferred(Area3D.PropertyName.Monitoring, false);
    }

    private void OnAreaEntered(Area3D area)
    {
        // Проверка типа с объявлением переменной: как dynamic_cast с проверкой на nullptr в C++.
        if (!_active || area is not HurtboxComponent hurtbox)
            return;

        // Add возвращает false, если элемент уже был: второй удар по той же цели за включение не проходит.
        if (!_alreadyHit.Add(hurtbox))
            return;

        Vector3 source = _origin?.GlobalPosition ?? GlobalPosition;
        hurtbox.TakeHit(Damage, source);
        EmitSignalHitLanded(hurtbox);
    }
}
