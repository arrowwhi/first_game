using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Замедление на время: модификатор скорости бега (<see cref="StatId.MoveSpeed"/>, доля, отрицательная) на
/// характеристиках цели, снимается сам по таймеру. Узел без сцены, дочерний <see cref="StatsComponent"/> цели:
/// живёт не дольше её. Источник модификатора — сам узел, поэтому у каждого наложения свой объект и снимается
/// только своё. Ставится статическим <see cref="Apply"/>.
/// </summary>
/// <remarks>
/// <para>
/// Ключ — кто замедляет (обычно эффект способности). Повторное наложение с тем же ключом на ту же цель не складывается,
/// а обновляет длительность (не короче оставшейся) и долю. Разные ключи складываются, как любые проценты
/// характеристики: так «Заморозка» добавляет своё полное замедление поверх обычного.
/// </para>
/// <para>
/// Враг читает скорость из своих характеристик (Enemy.MoveSpeed, не ниже 0) и сам пересчитывает скорость навигации
/// по их изменению, поэтому код врага о замедлении не знает. Цель удалена раньше таймера — узел уходит вместе с ней
/// (блок характеристик тоже), снимать нечего. Перезапуск захода перезагружает сцену: замедлений не остаётся.
/// </para>
/// </remarks>
public partial class SlowStatus : Node
{
    // Допуск сравнения времени, с: остаток копится вычитанием float-шагов delta (как у перезарядок).
    private const float TimeEpsilon = 1e-4f;

    private StatsComponent _stats = null!;
    private object _key = null!;

    /// <summary>Доля замедления: −0,5 — скорость −50%.</summary>
    public float Percent { get; private set; }

    /// <summary>Сколько секунд замедления осталось.</summary>
    public float TimeLeft { get; private set; }

    /// <summary>Кто замедляет: повторное наложение с этим ключом обновляет это замедление.</summary>
    public object Key => _key;

    /// <summary>
    /// Замедляет цель на <paramref name="percent"/> (отрицательная доля: −0,5 — вдвое) на <paramref name="duration"/> секунд.
    /// Есть замедление с тем же ключом — обновляет его. Цель удалена, вне дерева или длительность не положительная —
    /// ничего не делает и возвращает null.
    /// </summary>
    // static — метод класса, а не объекта, как static-функция-член в C++.
    public static SlowStatus? Apply(StatsComponent stats, object key, float percent, float duration)
    {
        if (!IsInstanceValid(stats) || !stats.IsInsideTree() || stats.IsQueuedForDeletion() || duration <= 0f)
            return null;

        SlowStatus? existing = Find(stats, key);
        if (existing != null)
        {
            existing.Refresh(percent, duration);
            return existing;
        }

        var status = new SlowStatus
        {
            Name = nameof(SlowStatus),
            _stats = stats,
            _key = key,
            Percent = percent,
            TimeLeft = duration,
        };
        // Своё имя на каждый узел: у одной цели может быть несколько замедлений с разными ключами.
        stats.AddChild(status, forceReadableName: true);
        stats.Block.AddModifier(new Modifier(StatId.MoveSpeed, ModifierKind.Percent, percent, status));
        return status;
    }

    /// <summary>Замедление цели с этим ключом; null — нет или уже снимается.</summary>
    public static SlowStatus? Find(StatsComponent stats, object key)
    {
        if (!IsInstanceValid(stats))
            return null;
        foreach (Node child in stats.GetChildren())
        {
            // ReferenceEquals — сравнение по адресу, как == у указателей в C++.
            if (child is SlowStatus status && !status.IsQueuedForDeletion() && ReferenceEquals(status._key, key))
                return status;
        }
        return null;
    }

    public override void _PhysicsProcess(double delta)
    {
        TimeLeft -= (float)delta;
        if (TimeLeft > TimeEpsilon)
            return;

        TimeLeft = 0f;
        SetPhysicsProcess(false);
        // Узел дочерний цели, поэтому её характеристики ещё на месте: снимаем только своё.
        if (IsInstanceValid(_stats))
            _stats.Block.RemoveBySource(this);
        QueueFree();
    }

    private void Refresh(float percent, float duration)
    {
        TimeLeft = Mathf.Max(TimeLeft, duration);
        if (Mathf.IsEqualApprox(percent, Percent))
            return;
        // Другая доля — заменить модификатор: снять свой и повесить новый.
        Percent = percent;
        _stats.Block.Batch(() =>
        {
            _stats.Block.RemoveBySource(this);
            _stats.Block.AddModifier(new Modifier(StatId.MoveSpeed, ModifierKind.Percent, percent, this));
        });
    }
}
