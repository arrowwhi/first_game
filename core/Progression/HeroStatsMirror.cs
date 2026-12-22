using Game.Core.Items;
using Game.Core.Stats;

namespace Game.Core.Progression;

/// <summary>
/// Держит блок характеристик героя в заходе равным характеристикам профиля (<see cref="HeroProfile.Stats"/>),
/// не делая блок общим. Копирует базы основных (стартовая база плюс разложенные очки) и повторяет модификаторы
/// действующих надетых предметов (<see cref="Equipment.ActiveItems"/>) с тем же источником — экземпляром предмета.
/// <para>
/// Всё остальное на блоке героя — модификаторы захода (усиления, способности) — зеркало не трогает: они живут
/// только у героя и в профиль не попадают. Поэтому блок героя и блок профиля разные объекты: общий блок
/// показал бы усиления захода на экране лагеря и унёс бы их в сохранение.
/// </para>
/// <para>
/// Пересчёт — по событиям профиля: <see cref="Equipment.SlotChanged"/>, <see cref="Equipment.ShieldActiveChanged"/>,
/// <see cref="HeroLevel.PointsChanged"/> (с ним меняются базы), <see cref="HeroProfile.ClassChanged"/> (база класса
/// меняется и без очков). Каждый пересчёт — одна пакетная правка
/// (<see cref="StatBlock.Batch"/>): подписчики блока героя не видят промежуточных значений.
/// Итоги совпадают с профилем, если у блока героя те же правила производных (<see cref="ProfileRules.Stats"/>)
/// и на нём нет модификаторов захода.
/// </para>
/// </summary>
// IDisposable — договорённость .NET «освободи ресурсы явно» (Dispose), ближе всего к деструктору C++,
// только вызывается вручную или через using. Здесь «ресурс» — подписки на события профиля.
public sealed class HeroStatsMirror : IDisposable
{
    private static readonly StatId[] Primaries = Enum.GetValues<StatId>().Where(id => id.IsPrimary()).ToArray();

    // Предметы, чьи модификаторы зеркало повесило на блок героя. Сравнение по ссылке, как std::set<T*>.
    private readonly HashSet<ItemInstance> _mirrored = new(ReferenceEqualityComparer.Instance);
    private bool _disposed;

    /// <summary>Подписывается на профиль и сразу приводит блок героя к нему.</summary>
    /// <exception cref="ArgumentNullException">Профиль или блок равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Блок героя — сам блок профиля: зеркалу нечего делать.</exception>
    public HeroStatsMirror(HeroProfile profile, StatBlock target)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(target);
        if (ReferenceEquals(profile.Stats, target))
            throw new ArgumentException("Блок героя совпадает с блоком профиля.", nameof(target));

        Profile = profile;
        Target = target;

        // Группа метода (OnSlotChanged) подписывается как обработчик: компилятор сам делает делегат,
        // как std::bind(&HeroStatsMirror::OnSlotChanged, this).
        profile.Equipment.SlotChanged += OnSlotChanged;
        profile.Equipment.ShieldActiveChanged += OnShieldActiveChanged;
        profile.HeroLevel.PointsChanged += Sync;
        profile.ClassChanged += OnClassChanged;
        Sync();
    }

    public HeroProfile Profile { get; }

    public StatBlock Target { get; }

    /// <summary>
    /// Приводит блок героя к профилю: базы основных, модификаторы предметов. Модификаторы с другими источниками
    /// не трогает. Повторный вызов без изменений профиля ничего не меняет и событий не даёт.
    /// После <see cref="Dispose"/> ничего не делает.
    /// </summary>
    public void Sync()
    {
        if (_disposed)
            return;

        // Порядок подписки важен: профиль подписан на PointsChanged раньше (в своём конструкторе),
        // поэтому здесь базы профиля уже новые.
        Target.Batch(() =>
        {
            foreach (StatId primary in Primaries)
                Target.SetBase(primary, Profile.Stats.GetBase(primary));

            var wanted = new HashSet<ItemInstance>(Profile.Equipment.ActiveItems(), ReferenceEqualityComparer.Instance);

            // ToArray — снимок: менять множество, пока по нему идёт foreach, нельзя.
            foreach (ItemInstance item in _mirrored.ToArray())
            {
                if (wanted.Contains(item))
                    continue;
                Target.RemoveBySource(item);
                _mirrored.Remove(item);
            }

            foreach (ItemInstance item in wanted)
            {
                if (!_mirrored.Add(item))
                    continue;
                // Те же объекты Modifier, что висят на профиле: запись неизменяемая, делить её между блоками можно.
                foreach (Modifier modifier in item.Modifiers())
                    Target.AddModifier(modifier);
            }
        });
    }

    /// <summary>
    /// Отписывается от профиля и снимает с блока героя модификаторы предметов (одной пакетной правкой).
    /// Базы основных остаются как есть. Повторный вызов ничего не делает.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        Profile.Equipment.SlotChanged -= OnSlotChanged;
        Profile.Equipment.ShieldActiveChanged -= OnShieldActiveChanged;
        Profile.HeroLevel.PointsChanged -= Sync;
        Profile.ClassChanged -= OnClassChanged;

        Target.Batch(() =>
        {
            foreach (ItemInstance item in _mirrored)
                Target.RemoveBySource(item);
        });
        _mirrored.Clear();
    }

    // Аргументы событий не нужны: Sync сверяет всё целиком.
    private void OnSlotChanged(EquipSlot slot, ItemInstance? item) => Sync();

    private void OnShieldActiveChanged(bool active) => Sync();

    private void OnClassChanged(HeroClass heroClass) => Sync();
}
