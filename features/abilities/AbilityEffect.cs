namespace Game.Abilities;

/// <summary>
/// Эффект одной способности в одном заходе: то, что способность делает с героем и с боем. Обычный объект C#, не узел.
/// Создаёт его ресурс способности (<see cref="AbilityDef.CreateEffect"/>) при первом взятии, хранит
/// <see cref="RunAbilitiesController"/> по Id способности. Ресурс общий для всех и только читается, а состояние
/// захода (сколько раз взята, подписки, модификаторы) живёт здесь.
/// </summary>
/// <remarks>
/// <para>
/// Жизнь эффекта: <see cref="Bind"/> (контекст захода) → <see cref="Take"/> на каждое взятие →
/// <see cref="Attach"/> / <see cref="Detach"/>, пока контроллер входит в дерево и выходит из него.
/// Всё, что эффект повесил на героя или на события, он вешает в <see cref="OnAttached"/> (и в <see cref="OnTaken"/>,
/// если уже подключён) и снимает в <see cref="OnDetached"/>: модификаторы — по источнику, где источник — сам эффект.
/// Новый заход — новая сцена и новые эффекты, поэтому отдельного «сброса» нет.
/// </para>
/// <para>
/// Это общая схема способностей шага 8 (docs: «Схема способностей»). Наследник переопределяет только нужные методы:
/// числовая пассивная — модификатор, механика — подписку на событие боя, применяемая — <see cref="ActiveAbilityEffect"/>.
/// </para>
/// </remarks>
// abstract class с virtual-методами — как базовый класс с виртуальными функциями в C++; protected virtual с пустым
// телом — «крючок», который наследник может переопределить, а может и нет.
public abstract class AbilityEffect
{
    protected AbilityEffect(AbilityDef def)
    {
        Def = def;
    }

    /// <summary>Ресурс способности: числа эффекта. Только читается.</summary>
    public AbilityDef Def { get; }

    /// <summary>Сколько раз способность взята в этом заходе. До первого <see cref="Take"/> — 0.</summary>
    public int TimesTaken { get; private set; }

    /// <summary>Эффект действует: контроллер в дереве, подписки и модификаторы на месте.</summary>
    public bool IsAttached { get; private set; }

    /// <summary>Контекст захода. До <see cref="Bind"/> — null; наследники читают его только после.</summary>
    protected AbilityContext Context { get; private set; } = null!;

    /// <summary>Отдаёт контекст захода. Зовёт контроллер один раз, сразу после создания эффекта.</summary>
    public void Bind(AbilityContext context)
    {
        Context = context;
    }

    /// <summary>Способность взята ещё раз: <paramref name="timesTaken"/> — сколько раз она теперь взята (с 1).</summary>
    public void Take(int timesTaken)
    {
        TimesTaken = timesTaken;
        OnTaken(timesTaken);
    }

    /// <summary>Включает эффект: подписки и модификаторы. Повторный вызов ничего не делает.</summary>
    public void Attach()
    {
        if (IsAttached)
            return;
        IsAttached = true;
        OnAttached();
    }

    /// <summary>Выключает эффект: снимает всё, что повесил <see cref="Attach"/>. Повторный вызов ничего не делает.</summary>
    public void Detach()
    {
        if (!IsAttached)
            return;
        IsAttached = false;
        OnDetached();
    }

    /// <summary>
    /// Очередное взятие. <see cref="TimesTaken"/> уже новое. Зовётся и до <see cref="Attach"/> (первое взятие
    /// до входа контроллера в дерево): тогда вешать на героя ещё нечего, это сделает <see cref="OnAttached"/>.
    /// </summary>
    protected virtual void OnTaken(int timesTaken)
    {
    }

    /// <summary>Подписаться и повесить модификаторы с учётом всех <see cref="TimesTaken"/> взятий.</summary>
    protected virtual void OnAttached()
    {
    }

    /// <summary>Отписаться и снять модификаторы.</summary>
    protected virtual void OnDetached()
    {
    }
}
