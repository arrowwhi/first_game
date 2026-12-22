using Godot;

namespace Game.Shared;

/// <summary>
/// Зона получения урона. Её находят зоны атаки (HitboxComponent) и вызывают TakeHit.
/// Слой выставляет сцена владельца: Layers.HeroHurtbox у героя, Layers.EnemyHurtbox у врагов.
/// Удар можно перехватить: если задан <see cref="Guard"/>, до здоровья доходит только то, что он пропустил.
/// </summary>
[GlobalClass]
public partial class HurtboxComponent : Area3D
{
    [Signal] public delegate void HitTakenEventHandler(float damage, Vector3 sourcePosition);

    /// <summary>
    /// Перехватчик (<see cref="Guard"/>) поглотил часть удара или весь удар: сколько поглощено и откуда удар.
    /// Приходит до HitTaken; при полном поглощении HitTaken не приходит.
    /// </summary>
    [Signal] public delegate void HitBlockedEventHandler(float absorbed, Vector3 sourcePosition);

    [Export] private HealthComponent _health = null!;

    /// <summary>
    /// Характеристики владельца: зона атаки берёт из них броню цели. Если не заданы, цель считается без брони.
    /// </summary>
    [Export] public StatsComponent? Stats { get; set; }

    /// <summary>
    /// Перехватчик удара: щит героя. null — урон идёт в здоровье целиком. Задаёт владелец из кода
    /// (интерфейс в редакторе не экспортируется).
    /// </summary>
    public IHitGuard? Guard { get; set; }

    public override void _Ready()
    {
        // Зона только «видна» другим и сама никого не ищет, поэтому маска пустая.
        CollisionMask = 0;
        // Флаги через SetDeferred: узел может появиться из обработчика сигнала физики, а там прямая запись запрещена.
        SetDeferred(Area3D.PropertyName.Monitoring, false);
        SetDeferred(Area3D.PropertyName.Monitorable, true);
    }

    /// <summary>
    /// Передаёт урон в здоровье и шлёт HitTaken. Возвращает true, если урон нанесён;
    /// false — если владелец уже мёртв или урон не положительный (тогда HitTaken не шлётся).
    /// С перехватчиком (<see cref="Guard"/>) сначала зовётся он: поглощённое уходит в HitBlocked,
    /// в здоровье и HitTaken — только прошедшее. Поглощён весь удар — здоровье не трогается,
    /// HitTaken не шлётся и возвращается false.
    /// </summary>
    public bool TakeHit(float damage, Vector3 sourcePosition)
    {
        if (damage <= 0f || _health.IsDead)
            return false;

        if (Guard != null)
        {
            // Перехватчик — узел, который могли удалить раньше зоны: такой больше не перехватывает.
            if (Guard is GodotObject guardObject && !IsInstanceValid(guardObject))
            {
                Guard = null;
            }
            else
            {
                // Перехватчик не может ни добавить урон, ни вернуть отрицательный.
                float passed = Mathf.Clamp(Guard.Filter(damage, sourcePosition), 0f, damage);
                float absorbed = damage - passed;
                if (absorbed > 0f)
                    EmitSignalHitBlocked(absorbed, sourcePosition);
                if (passed <= 0f)
                    return false;
                damage = passed;
            }
        }

        _health.TakeDamage(damage);
        EmitSignalHitTaken(damage, sourcePosition);
        return true;
    }
}
