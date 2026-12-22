using Godot;

namespace Game.Enemies;

/// <summary>
/// Выход стрелка на линию огня: цель закрыта стеной или колонной, и стрелок идёт к ней по навигационной сетке.
/// Путь по сетке огибает препятствие, поэтому через несколько шагов стрелок выходит из-за края колонны и видит цель.
/// Когда линия огня открыта не меньше <see cref="_clearTime"/> и в состоянии прошло не меньше <see cref="_minTime"/>,
/// стрелок возвращается в <see cref="_next"/> (держание дистанции), а оттуда стреляет.
/// </summary>
/// <remarks>
/// Простейший вариант: идти к цели, а не искать лучшую точку сбоку. Он всегда приводит к линии огня (вплотную
/// к цели стены между ними нет), а держание дистанции потом само отводит стрелка, если он подошёл слишком близко.
/// </remarks>
[GlobalClass]
public partial class ArcherRepositionState : EnemyState
{
    private const float TimeEpsilon = 1e-4f;

    /// <summary>Куда, когда цель снова видно. Обычно KeepDistance.</summary>
    [Export] private EnemyState _next = null!;

    /// <summary>Выстрел стрелка: по нему проверяется линия огня.</summary>
    [Export] private RangedAttackState _shot = null!;

    /// <summary>Сколько секунд подряд цель должна быть видна, чтобы закончить перестановку.</summary>
    [Export] private float _clearTime = 0.2f;

    /// <summary>
    /// Наименьшее время в перестановке, с. Вместе с _clearTime и задержкой держания дистанции не даёт
    /// стрелку метаться между стойкой и перестановкой, когда цель стоит у самого края колонны.
    /// </summary>
    [Export] private float _minTime = 0.5f;

    private float _clearFor;

    // Стрелок идёт, как в погоне: стоящий кадр (например, кадр входа) уступает дорогу соседям.
    public override bool YieldsWhenStanding => true;

    protected override void Enter()
    {
        _clearFor = 0f;
        Enemy.PlayAnimation(Enemy.MoveAnimation);
    }

    protected override EnemyState? PhysicsUpdate(double delta)
    {
        _clearFor = _shot.HasLineOfFire() ? _clearFor + (float)delta : 0f;
        if (TimeInState + TimeEpsilon >= _minTime && _clearFor + TimeEpsilon >= _clearTime)
            return _next;

        Enemy.NavigateTo(Enemy.Target!.GlobalPosition);
        return null;
    }
}
