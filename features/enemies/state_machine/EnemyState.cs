using Godot;

namespace Game.Enemies;

/// <summary>
/// Одно состояние врага: узел-ребёнок <see cref="EnemyStateMachine"/>. Новое поведение — новый наследник
/// в папке своего врага и новый узел в его наследуемой сцене; общий код при этом не правится.
/// </summary>
/// <remarks>
/// Состояние не зовёт машину и не ищет родителя. Переход — это возвращаемое значение <see cref="PhysicsUpdate"/>:
/// следующее состояние или null («остаться»). Соседние состояния, в которые можно перейти, задаются в сцене
/// полями <c>[Export]</c>, поэтому наследуемая сцена перепривязывает переходы, не удаляя узлов базовой.
/// Ссылку на врага состояние получает от машины через <see cref="Setup"/>: враг здесь — набор помощников
/// (идти, стоять, повернуться, проиграть клип), а не начальник, которому шлют сигналы.
/// </remarks>
// abstract — как класс с чисто виртуальной функцией в C++: узел создаётся только из наследника.
public abstract partial class EnemyState : Node
{
    private Enemy? _enemy;

    /// <summary>Враг, которому принадлежит состояние. Задаётся машиной до первого Enter.</summary>
    // `_enemy!` — «здесь точно не null»: компилятор верит на слово, как разыменование указателя без проверки в C++.
    protected Enemy Enemy => _enemy!;

    /// <summary>Сколько секунд враг в этом состоянии с последнего входа.</summary>
    public float TimeInState { get; private set; }

    /// <summary>
    /// Нужна ли живая цель. Если цель умерла или удалена, машина сама уводит врага из такого состояния
    /// в покой (Idle), и состояниям не нужно проверять это каждое. Покой, оглушение и смерть цели не требуют.
    /// </summary>
    public virtual bool RequiresTarget => true;

    /// <summary>
    /// Прерывает ли попадание это состояние оглушением. Рывок босса может вернуть false («не сбить»).
    /// </summary>
    public virtual bool CanBeInterruptedByHit => true;

    /// <summary>
    /// Если в кадре этого состояния движение не задано (в том числе в кадре перехода в него), враг не стоит
    /// столбом, а уступает дорогу соседям: берёт безопасную скорость обхода (RVO) при нулевой желаемой
    /// и поворачивается по ходу. Так ведёт себя погоня; атака, оглушение и покой стоят жёстко.
    /// </summary>
    public virtual bool YieldsWhenStanding => false;

    /// <summary>Зовёт машина один раз, до первого входа в любое состояние. Наследник донастраивается в OnSetup.</summary>
    public void Setup(Enemy enemy)
    {
        _enemy = enemy;
        OnSetup();
    }

    // Публичные невиртуальные обёртки вокруг виртуальных методов: время в состоянии считает база,
    // наследник его не забудет. В C++ это приём NVI (non-virtual interface).

    /// <summary>Вход в состояние: обнуляет время и зовёт Enter.</summary>
    public void EnterState()
    {
        TimeInState = 0f;
        Enter();
    }

    /// <summary>Выход из состояния: зовёт Exit.</summary>
    public void ExitState() => Exit();

    /// <summary>Кадр физики в состоянии: прибавляет время и зовёт PhysicsUpdate. Возвращает переход или null.</summary>
    public EnemyState? UpdateState(double delta)
    {
        TimeInState += (float)delta;
        return PhysicsUpdate(delta);
    }

    /// <summary>Донастройка после Setup: например, взять свой наследник EnemyDef из Enemy.Def.</summary>
    protected virtual void OnSetup() { }

    /// <summary>Вход: клип, сброс своих счётчиков.</summary>
    protected virtual void Enter() { }

    /// <summary>Выход по любой причине, в том числе по прерыванию: выключить свои зоны, убрать подсветку.</summary>
    protected virtual void Exit() { }

    /// <summary>
    /// Кадр физики. Движение задаётся помощниками врага (NavigateTo, SetPlanarVelocity); без них враг стоит.
    /// Возвращает следующее состояние или null.
    /// </summary>
    protected abstract EnemyState? PhysicsUpdate(double delta);
}
