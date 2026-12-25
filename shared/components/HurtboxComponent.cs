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

    /// <summary>
    /// Шаг 12: итог удара для отклика (цифры урона, вспышки частиц): сколько дошло до здоровья, сколько поглотил
    /// перехватчик, был ли удар критическим и откуда он пришёл. Приходит один раз на удар и последним: после HitBlocked,
    /// сигналов здоровья и HitTaken. Не приходит, если не случилось ничего (оба числа 0). dealt — 0, если здоровье
    /// удар не приняло: неуязвимость или перехват смертельного удара (дополнительная жизнь), хотя HitTaken при этом пришёл.
    /// </summary>
    [Signal] public delegate void HitResolvedEventHandler(float dealt, float absorbed, bool isCritical, Vector3 sourcePosition);

    [Export] private HealthComponent _health = null!;

    /// <summary>
    /// Характеристики владельца: зона атаки берёт из них броню цели. Если не заданы, цель считается без брони.
    /// </summary>
    [Export] public StatsComponent? Stats { get; set; }

    /// <summary>
    /// Перехватчик удара: щит героя или барьер мага — тот, что стоит у героя на ПКМ. null — урон идёт в здоровье
    /// целиком. Задаёт владелец из кода (интерфейс в редакторе не экспортируется).
    /// </summary>
    public IHitGuard? Guard { get; set; }

    /// <summary>
    /// Множитель урона, который прошёл мимо перехватчика: 0,8 — владелец получает на 20 % меньше. Щит при этом
    /// тратит прочность на весь удар. Ставит талант «Толстая кожа».
    /// </summary>
    public float DamageTakenFactor { get; set; } = 1f;

    /// <summary>
    /// Сколько здоровья снял последний удар на деле: не больше остатка здоровья, 0 — удар поглощён или не принят
    /// (неуязвимость). Читать сразу после удара, например в обработчике HitLanded: по нему лечит вампиризм.
    /// </summary>
    public float LastHealthLoss { get; private set; }

    /// <summary>Владелец зоны мёртв. В обработчике HitLanded значит, что убил именно этот удар: мёртвых зона не бьёт.</summary>
    public bool IsOwnerDead => _health.IsDead;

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
    /// false — если владелец уже мёртв, урон не положительный или его целиком поглотил перехватчик
    /// (тогда HitTaken не шлётся). Подробный итог — <see cref="TakeHitDetailed"/>.
    /// </summary>
    public bool TakeHit(float damage, Vector3 sourcePosition)
    {
        return TakeHitDetailed(damage, sourcePosition).IsDealt;
    }

    /// <summary>
    /// То же, что <see cref="TakeHit"/>, но возвращает, сколько урона дошло до здоровья и сколько поглотил
    /// перехватчик (<see cref="Guard"/>). С перехватчиком сначала зовётся он: поглощённое уходит в HitBlocked,
    /// в здоровье и HitTaken — только прошедшее. Поглощён весь удар — здоровье не трогается, HitTaken не шлётся.
    /// </summary>
    /// <param name="unblockable">
    /// Неблокируемый удар (<see cref="HitboxComponent.Unblockable"/>): перехватчик не зовётся, урон идёт как без него.
    /// Исключение — перехватчик с <see cref="IHitGuard.CatchesUnblockable"/> (барьер мага): он принимает и такой удар.
    /// </param>
    /// <param name="isCritical">
    /// Удар критический (его посчитала зона атаки): только передаётся в HitResolved, на урон не влияет.
    /// </param>
    /// <param name="react">
    /// false — удар «без реакции»: урон проходит и HitResolved (цифра урона) отправляется, а HitTaken нет — владелец
    /// не вспыхивает и не оглушается. Так бьют шипы на щите. По умолчанию true: всё как обычно.
    /// </param>
    // Параметры со значением по умолчанию — как в C++: старые вызовы с двумя и тремя аргументами не меняются.
    public HitResult TakeHitDetailed(float damage, Vector3 sourcePosition, bool unblockable = false, bool isCritical = false,
        bool react = true)
    {
        return TakeHitFrom(damage, new HitSource(sourcePosition), unblockable, isCritical, react);
    }

    /// <summary>
    /// То же, что <see cref="TakeHitDetailed"/>, но с полным источником удара (<see cref="HitSource"/>): перехватчик
    /// получает его через <see cref="IHitGuard.FilterHit"/> и знает, чей удар принял. Так бьёт зона атаки
    /// (<see cref="HitboxComponent"/>); сигналы и итог те же.
    /// </summary>
    // in — передача по ссылке только для чтения, как const HitSource& в C++.
    public HitResult TakeHitFrom(float damage, in HitSource source, bool unblockable = false, bool isCritical = false,
        bool react = true)
    {
        Vector3 sourcePosition = source.Position;
        LastHealthLoss = 0f;
        if (damage <= 0f || _health.IsDead)
            return default;

        float absorbed = 0f;
        if (Guard != null && (!unblockable || Guard.CatchesUnblockable))
        {
            // Перехватчик — узел, который могли удалить раньше зоны: такой больше не перехватывает.
            if (Guard is GodotObject guardObject && !IsInstanceValid(guardObject))
            {
                Guard = null;
            }
            else
            {
                // Перехватчик не может ни добавить урон, ни вернуть отрицательный.
                float passed = Mathf.Clamp(Guard.FilterHit(damage, source), 0f, damage);
                absorbed = damage - passed;
                if (absorbed > 0f)
                    EmitSignalHitBlocked(absorbed, sourcePosition);
                if (passed <= 0f)
                {
                    EmitSignalHitResolved(0f, absorbed, isCritical, sourcePosition);
                    return new HitResult(0f, absorbed);
                }
                damage = passed;
            }
        }

        damage *= Mathf.Max(DamageTakenFactor, 0f);
        float healthBefore = _health.Current;
        _health.TakeDamage(damage);
        LastHealthLoss = Mathf.Max(healthBefore - _health.Current, 0f);
        if (react)
            EmitSignalHitTaken(damage, sourcePosition);

        // Здоровье могло удар не принять (неуязвимость, перехват смерти): отклику тогда показывать нечего.
        float applied = _health.Current < healthBefore ? damage : 0f;
        if (applied > 0f || absorbed > 0f)
            EmitSignalHitResolved(applied, absorbed, isCritical, sourcePosition);
        return new HitResult(damage, absorbed);
    }
}
