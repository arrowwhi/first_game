namespace Game.Core.Combat;

/// <summary>
/// Счёт взмахов подряд для «Кругового удара» (DESIGN.md, 6.7): каждый N-й взмах — особый, после него счёт с нуля.
/// Долго без атаки — счёт тоже с нуля. Время идёт только через <see cref="Idle"/>.
/// </summary>
public sealed class SwingCounter
{
    private float _idle;

    /// <summary>Сколько взмахов сделано после последнего особого.</summary>
    public int Count { get; private set; }

    /// <summary>Взмах сделан. <c>true</c> — он особый: счёт дошёл до <paramref name="every"/>.</summary>
    /// <param name="every">Какой по счёту взмах особый. Число могло уменьшиться посреди счёта.</param>
    /// <exception cref="ArgumentOutOfRangeException">Число меньше 1.</exception>
    public bool Swing(int every)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(every, 1);
        _idle = 0f;
        Count++;
        if (Count < every)
            return false;
        Count = 0;
        return true;
    }

    /// <summary>Прошло <paramref name="dt"/> секунд без атаки; набралось <paramref name="resetTime"/> — счёт сброшен.</summary>
    public void Idle(float dt, float resetTime)
    {
        TimerMath.ThrowIfBadStep(dt);
        if (Count == 0)
            return;
        _idle += dt;
        if (_idle + TimerMath.Epsilon >= resetTime)
            Reset();
    }

    /// <summary>Идёт атака: отсчёт простоя начинается заново.</summary>
    public void KeepAlive() => _idle = 0f;

    public void Reset()
    {
        Count = 0;
        _idle = 0f;
    }
}
