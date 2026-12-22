using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Progression;

/// <summary>
/// Незавершённая раскладка свободных очков героя на экране характеристик (DESIGN.md, 6.2): игрок нажимает «+» и «−»,
/// видит, как изменятся характеристики, и только потом применяет. Пока раскладка не применена, профиль не меняется.
/// <para>
/// ЧЕРНОВИК правил экрана: «+» добавляет очко, пока остаются свободные; «−» снимает только ещё не применённые очки;
/// <see cref="TryApply"/> переносит раскладку в профиль через <see cref="HeroLevel.TryAllocate"/>;
/// <see cref="Clear"/> отменяет её. Уже применённые очки отсюда не снимаются: бесплатного сброса нет,
/// а платный (<see cref="HeroLevel.ResetAllocation"/>) не решён.
/// </para>
/// <para>
/// Предпросмотр — <see cref="Preview"/>: отдельный <see cref="StatBlock"/> по тем же правилам, с базами основных
/// от уровня плюс черновик и с модификаторами надетых предметов. Числа считает Core, экран их только показывает.
/// </para>
/// Отказ (нет свободных очков, нечего снять) возвращается как <c>false</c> и ничего не меняет.
/// Исключения — только на ошибки вызова: производная характеристика вместо основной, <c>null</c>.
/// </summary>
public sealed class AllocationDraft
{
    private static readonly StatId[] Primaries = Enum.GetValues<StatId>().Where(id => id.IsPrimary()).ToArray();

    private readonly Dictionary<StatId, int> _pending = new();

    /// <summary>Пустой черновик для профиля.</summary>
    /// <exception cref="ArgumentNullException">Профиль равен <c>null</c>.</exception>
    public AllocationDraft(HeroProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        Profile = profile;
        foreach (StatId primary in Primaries)
            _pending[primary] = 0;
        Pending = _pending.AsReadOnly();
    }

    /// <summary>
    /// Черновик изменился: добавлено или снято очко, раскладка отменена или применена.
    /// Изменения самого профиля (опыт, уровень, свободные очки) приходят событиями <see cref="HeroLevel"/>.
    /// </summary>
    public event Action? Changed;

    public HeroProfile Profile { get; }

    /// <summary>Не применённые очки по четырём основным; обёртка только для чтения.</summary>
    public IReadOnlyDictionary<StatId, int> Pending { get; }

    /// <summary>Сколько очков в черновике всего.</summary>
    public int TotalPending => _pending.Values.Sum();

    /// <summary>В черновике ничего нет: применять и отменять нечего.</summary>
    public bool IsEmpty => TotalPending == 0;

    /// <summary>
    /// Сколько свободных очков профиля ещё не занято черновиком. Не меньше нуля, даже если свободных очков
    /// в профиле стало меньше, чем в черновике (тогда <see cref="TryApply"/> откажет).
    /// </summary>
    public int Remaining => Math.Max(0, Profile.HeroLevel.UnspentPoints - TotalPending);

    /// <summary>Сколько очков черновика лежит в основной характеристике.</summary>
    /// <exception cref="ArgumentException">Характеристика не основная.</exception>
    public int PendingTo(StatId primary)
    {
        RequirePrimary(primary);
        return _pending[primary];
    }

    /// <summary>Можно ли добавить очко: есть свободные очки, не занятые черновиком.</summary>
    /// <exception cref="ArgumentException">Характеристика не основная.</exception>
    public bool CanAdd(StatId primary)
    {
        RequirePrimary(primary);
        return Remaining > 0;
    }

    /// <summary>Можно ли снять очко: в этой основной есть очки черновика. Применённые очки не снимаются.</summary>
    /// <exception cref="ArgumentException">Характеристика не основная.</exception>
    public bool CanRemove(StatId primary) => PendingTo(primary) > 0;

    /// <summary>Добавляет одно очко в основную. Отказ, если свободных очков не осталось.</summary>
    /// <exception cref="ArgumentException">Характеристика не основная.</exception>
    public bool TryAdd(StatId primary)
    {
        if (!CanAdd(primary))
            return false;

        _pending[primary]++;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Снимает одно очко черновика из основной. Отказ, если в ней нет очков черновика.</summary>
    /// <exception cref="ArgumentException">Характеристика не основная.</exception>
    public bool TryRemove(StatId primary)
    {
        if (!CanRemove(primary))
            return false;

        _pending[primary]--;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Отменяет раскладку: черновик пустеет. Пустой черновик ничего не делает, события нет.</summary>
    public void Clear()
    {
        if (IsEmpty)
            return;

        ResetPending();
        Changed?.Invoke();
    }

    /// <summary>
    /// Переносит раскладку в профиль: для каждой основной с очками — <see cref="HeroLevel.TryAllocate"/>.
    /// Черновик после этого пуст. Отказ (<c>false</c>, ничего не меняется), если черновик пуст или очков в нём
    /// больше, чем свободных в профиле: раскладка переносится целиком или никак.
    /// <para>
    /// Черновик очищается до вызовов <c>TryAllocate</c>: подписчики <see cref="HeroLevel.PointsChanged"/> и
    /// <see cref="StatBlock.Changed"/> уже видят пустой черновик, и предпросмотр не считает очки дважды.
    /// </para>
    /// </summary>
    public bool TryApply()
    {
        int total = TotalPending;
        if (total == 0 || total > Profile.HeroLevel.UnspentPoints)
            return false;

        // Копия словаря: сам черновик очищается раньше, чем очки уходят в профиль.
        var applied = new Dictionary<StatId, int>(_pending);
        ResetPending();
        foreach ((StatId primary, int points) in applied)
        {
            if (points > 0)
                Profile.HeroLevel.TryAllocate(primary, points);
        }

        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Характеристики героя, какими они станут после <see cref="TryApply"/>. Новый блок по правилам профиля:
    /// базы основных записывает <see cref="HeroLevel.ApplyTo(StatBlock, Func{StatId, float})"/> (база класса
    /// <see cref="HeroProfile.StartingPrimary"/> + применённые очки), к ним прибавляются
    /// очки черновика, затем вешаются модификаторы надетых предметов — тех, что действуют сейчас
    /// (щит — только если <see cref="Equipment.IsShieldActive"/>). С пустым черновиком итоги совпадают
    /// с <see cref="HeroProfile.Stats"/>.
    /// <para>
    /// Блок отдельный: профиль не меняется и событий у его подписчиков нет. Модификаторы других источников
    /// в предпросмотр не попадают: в профиле их нет, способности действуют только в заходе.
    /// </para>
    /// </summary>
    // Новый объект на каждый вызов: экран считает предпросмотр на каждое обновление, характеристик всего 17.
    public StatBlock Preview()
    {
        var preview = new StatBlock(Profile.Rules.Stats);
        Profile.HeroLevel.ApplyTo(preview, Profile.StartingPrimary);
        preview.Batch(() =>
        {
            foreach ((StatId primary, int points) in _pending)
            {
                if (points > 0)
                    preview.SetBase(primary, preview.GetBase(primary) + points);
            }

            Equipment equipment = Profile.Equipment;
            foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
            {
                if (equipment.Get(slot) is not { } item)
                    continue;
                if (slot == EquipSlot.Shield && !equipment.IsShieldActive)
                    continue;
                foreach (Modifier modifier in item.Modifiers())
                    preview.AddModifier(modifier);
            }
        });
        return preview;
    }

    private void ResetPending()
    {
        foreach (StatId primary in Primaries)
            _pending[primary] = 0;
    }

    // Имя параметра совпадает с параметром вызывающих методов: оно попадает в ParamName исключения.
    private static void RequirePrimary(StatId primary)
    {
        if (!primary.IsPrimary())
            throw new ArgumentException($"{primary} не основная характеристика: очки раскладываются только в основные.", nameof(primary));
    }
}
