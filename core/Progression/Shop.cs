using Game.Core.Items;

namespace Game.Core.Progression;

/// <summary>
/// Магазин в лагере (DESIGN.md, 9): ассортимент случайных предметов, покупка в рюкзак и продажа из рюкзака.
/// Ассортимент пересоздаётся целиком через <c>Restock</c> после каждого захода.
/// Цены считает <see cref="PriceRules"/>.
/// <para>
/// Отказ покупки возвращается как <see cref="PurchaseResult"/>, отказ продажи как <c>false</c>; при отказе ничего не меняется.
/// Исключения — только на ошибки вызова и испорченное состояние.
/// </para>
/// <para>
/// Ограничение, как у <see cref="ItemTransfer"/>: атомарность держится, пока подписчики событий кошелька,
/// рюкзака и магазина не меняют их во время покупки или продажи. Проверки делаются до первого изменения;
/// если обработчик между шагами сделал следующий шаг невозможным, метод бросает <see cref="InvalidOperationException"/>,
/// а сделанные шаги остаются.
/// </para>
/// </summary>
public sealed class Shop
{
    private readonly List<ItemInstance> _stock = new();
    private readonly IReadOnlyList<ItemInstance> _stockView;

    /// <summary>Магазин с пустым ассортиментом: его заполнит первый <c>Restock</c>.</summary>
    // `: this(...)` — вызов другого конструктора этого класса, как делегирующий конструктор в C++11.
    public Shop(ShopRules rules, PriceRules prices)
        : this(rules, prices, [])
    {
    }

    /// <summary>
    /// Магазин с готовым ассортиментом, без генерации: так он восстанавливается из сохранения.
    /// Предметов не больше <see cref="ShopRules.StockSize"/> (часть могла быть уже куплена), без <c>null</c> и без повторов по ссылке.
    /// </summary>
    /// <exception cref="ArgumentNullException">Аргумент или предмет равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Предметов больше размера ассортимента или один экземпляр встречается дважды.</exception>
    public Shop(ShopRules rules, PriceRules prices, IEnumerable<ItemInstance> stock)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(stock);

        var seen = new HashSet<ItemInstance>(ReferenceEqualityComparer.Instance);
        foreach (ItemInstance item in stock)
        {
            if (item is null)
                throw new ArgumentNullException(nameof(stock), "В ассортименте есть пустой элемент.");
            if (!seen.Add(item))
                throw new ArgumentException("Один предмет встречается в ассортименте дважды.", nameof(stock));
            _stock.Add(item);
        }

        if (_stock.Count > rules.StockSize)
            throw new ArgumentException($"В ассортименте {_stock.Count} предметов, а помещается {rules.StockSize}.", nameof(stock));

        Rules = rules;
        Prices = prices;
        _stockView = _stock.AsReadOnly();
    }

    /// <summary>Ассортимент изменился: обновлён, куплен предмет. Приходит после того, как изменение применено.</summary>
    public event Action? StockChanged;

    public ShopRules Rules { get; }

    public PriceRules Prices { get; }

    /// <summary>Предметы на продажу по порядку. Вид только для чтения; для сохранения достаточно этого списка.</summary>
    public IReadOnlyList<ItemInstance> Stock => _stockView;

    /// <summary>Цена покупки предмета в магазине.</summary>
    public int BuyPrice(ItemInstance item) => Prices.BuyPrice(item);

    /// <summary>Сколько золота даст продажа предмета.</summary>
    public int SellPrice(ItemInstance item) => Prices.SellPrice(item);

    /// <summary>
    /// Пересоздаёт ассортимент целиком: <see cref="ShopRules.StockSize"/> новых предметов, прежние пропадают.
    /// Для каждого предмета по порядку: база равновероятно из <see cref="ShopStockSource.Bases"/>, редкость по весам
    /// <see cref="ShopRules.RarityWeights"/>, бонусы из набора этой базы — через <see cref="ItemGenerator"/>.
    /// При одном зерне и одних данных получается тот же ассортимент.
    /// </summary>
    /// <param name="itemLevel">
    /// Уровень всех предметов, не меньше 1. ЧЕРНОВИК: <see cref="HeroProfile.RestockShop"/> передаёт уровень
    /// высшей открытой ступени героя (<see cref="DifficultyTiers.HighestOverall"/>).
    /// </param>
    /// <param name="source">Базы и наборы бонусов.</param>
    /// <param name="rng">Источник случайности.</param>
    /// <exception cref="ArgumentNullException">Аргумент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Набор бонусов неверен (см. <see cref="ItemGenerator.Generate"/>).</exception>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1.</exception>
    public void Restock(int itemLevel, ShopStockSource source, Random rng)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(itemLevel, 1);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rng);

        RestockCore(itemLevel, rarityFloor: null, source, rng);
    }

    /// <summary>
    /// То же, что <see cref="Restock(int, ShopStockSource, Random)"/>, но редкость каждого предмета поднимается «полом»
    /// ступени (DESIGN.md, 9): лучшая из броска по <see cref="ShopRules.RarityWeights"/> и броска по
    /// <paramref name="rarityFloor"/> (<see cref="ItemGenerator.RaiseToFloor"/>), как у добычи с монстров.
    /// Порядок обращений к <paramref name="rng"/> для каждого предмета: база (с классом — до трёх бросков),
    /// редкость, пол (если он может поднять редкость), бонусы. Поэтому при поле «только обычный» ассортимент тот же, что без пола, при том же зерне.
    /// </summary>
    /// <param name="itemLevel">Уровень всех предметов, не меньше 1.</param>
    /// <param name="rarityFloor">
    /// Веса пола, обычно <see cref="TierSpec.LootRarityWeights"/> ступени, по которой выбран уровень. Правила как у
    /// <see cref="ItemGenerator.RollRarity"/>.
    /// </param>
    /// <param name="source">Базы и наборы бонусов.</param>
    /// <param name="rng">Источник случайности.</param>
    /// <param name="heroClass">
    /// Класс героя на момент обновления: база выбирается «чаще своё» (<see cref="LootRoller.PickBaseIndex"/>, DESIGN.md, 6.6).
    /// <see cref="HeroClass.None"/> — без предпочтения, база равновероятно и тем же расходом генератора, что до классов.
    /// </param>
    /// <param name="ownClassChance">Доля своего класса среди классовых предметов, в [0, 1]. Без класса не используется.</param>
    /// <exception cref="ArgumentNullException">Аргумент равен <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Все веса пола нулевые или набор бонусов неверен.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1, вес пола неверен, класс вне перечисления или шанс вне [0, 1].</exception>
    // Класс и шанс — необязательные параметры в конце: прежние вызовы компилируются и работают как были.
    public void Restock(
        int itemLevel,
        IReadOnlyDictionary<Rarity, float> rarityFloor,
        ShopStockSource source,
        Random rng,
        HeroClass heroClass = HeroClass.None,
        float ownClassChance = 0f)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(itemLevel, 1);
        ArgumentNullException.ThrowIfNull(rarityFloor);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rng);
        // Проверка пола до первого броска: при неверных весах прежний ассортимент остаётся как был.
        ItemGenerator.CheckWeights(rarityFloor, nameof(rarityFloor));
        if (!Enum.IsDefined(heroClass))
            throw new ArgumentOutOfRangeException(nameof(heroClass), heroClass, "Неизвестный класс героя.");
        if (!(ownClassChance >= 0f && ownClassChance <= 1f))
            throw new ArgumentOutOfRangeException(nameof(ownClassChance), ownClassChance, "Шанс своего класса должен быть в [0, 1].");

        RestockCore(itemLevel, rarityFloor, source, rng, heroClass, ownClassChance);
    }

    // Общее тело всех перегрузок. rarityFloor == null — без пола, ровно как до его появления;
    // heroClass == None — база равновероятно, одним броском, как до классов.
    private void RestockCore(
        int itemLevel,
        IReadOnlyDictionary<Rarity, float>? rarityFloor,
        ShopStockSource source,
        Random rng,
        HeroClass heroClass = HeroClass.None,
        float ownClassChance = 0f)
    {
        // Новый ассортимент собирается целиком до замены: если генератор бросит, прежний останется.
        var fresh = new List<ItemInstance>(Rules.StockSize);
        for (int i = 0; i < Rules.StockSize; i++)
        {
            int index = LootRoller.PickBaseIndex(source.Bases, heroClass, ownClassChance, rng);
            Rarity rarity = ItemGenerator.RollRarity(Rules.RarityWeights, rng);
            if (rarityFloor != null)
                rarity = ItemGenerator.RaiseToFloor(rarity, rarityFloor, rng);
            fresh.Add(ItemGenerator.Generate(source.Bases[index], itemLevel, rarity, source.AffixesAt(index), rng));
        }

        _stock.Clear();
        _stock.AddRange(fresh);
        StockChanged?.Invoke();
    }

    /// <summary>
    /// То же, что <see cref="Restock(int, ShopStockSource, Random)"/>, но набор бонусов выбирается по типу предмета
    /// базы: <paramref name="affixPools"/>[слот], нет записи — без бонусов. Для данных, где у всего оружия один набор.
    /// </summary>
    /// <param name="itemLevel">Уровень всех предметов, не меньше 1.</param>
    /// <param name="bases">Из каких баз выбирать. Не пустой, без <c>null</c>.</param>
    /// <param name="affixPools">Набор бонусов для каждого типа предмета; нет записи — у предметов этого типа бонусов нет.</param>
    /// <param name="rng">Источник случайности.</param>
    /// <exception cref="ArgumentNullException">Аргумент или база равны <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Список баз пуст или набор бонусов неверен (см. <see cref="ItemGenerator.Generate"/>).</exception>
    /// <exception cref="ArgumentOutOfRangeException">Уровень меньше 1.</exception>
    public void Restock(
        int itemLevel,
        IReadOnlyList<ItemBaseSpec> bases,
        IReadOnlyDictionary<ItemSlot, IReadOnlyList<AffixSpec>> affixPools,
        Random rng)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(itemLevel, 1);
        ArgumentNullException.ThrowIfNull(bases);
        ArgumentNullException.ThrowIfNull(affixPools);
        ArgumentNullException.ThrowIfNull(rng);

        // Порядок обращений к rng тот же: база, редкость, бонусы. Поэтому ассортимент при том же зерне не изменился.
        Restock(itemLevel, new ShopStockSource(bases, b => affixPools.GetValueOrDefault(b.Slot)), rng);
    }

    /// <summary>
    /// Покупает предмет из ассортимента: золото списывается, предмет кладётся в конец рюкзака и уходит из ассортимента.
    /// Проверки по порядку: предмет есть в ассортименте, хватает золота, в рюкзаке есть место. При отказе ничего не меняется.
    /// События: сперва кошелька, затем рюкзака, затем <see cref="StockChanged"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException">Аргумент равен <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Этот экземпляр уже лежит в рюкзаке (испорченное состояние) или подписчик изменил кошелёк или рюкзак во время покупки.
    /// </exception>
    public PurchaseResult TryBuy(ItemInstance item, Wallet wallet, Backpack backpack)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(backpack);

        int index = IndexOf(item);
        if (index < 0)
            return PurchaseResult.NotInStock;
        int price = BuyPrice(item);
        if (!wallet.CanAfford(price))
            return PurchaseResult.NotEnoughGold;
        if (backpack.IsFull)
            return PurchaseResult.BackpackFull;
        if (backpack.Contains(item))
            throw new InvalidOperationException("Предмет из ассортимента уже лежит в рюкзаке: состояние испорчено.");

        // Все проверки пройдены: дальше все шаги успешны, если подписчики не вмешались (см. описание класса).
        if (!wallet.TrySpend(price))
            throw new InvalidOperationException("Золото не списалось после успешной проверки: состояние изменили во время покупки.");
        if (!backpack.TryAdd(item))
            throw new InvalidOperationException("Предмет не лёг в рюкзак после успешной проверки: состояние изменили во время покупки.");
        // Подписчик мог обновить ассортимент: тогда номер устарел, ищем заново.
        index = IndexOf(item);
        if (index >= 0)
            _stock.RemoveAt(index);
        StockChanged?.Invoke();
        return PurchaseResult.Bought;
    }

    /// <summary>
    /// Продаёт предмет из рюкзака: золото прибавляется на <see cref="SellPrice"/>, предмет уходит из рюкзака.
    /// В ассортимент магазина проданный предмет не попадает. Надетые предметы магазин не продаёт:
    /// экран сначала снимает предмет в рюкзак (<see cref="ItemTransfer.UnequipToBackpack"/>).
    /// События: сперва кошелька, затем рюкзака.
    /// </summary>
    /// <returns><c>true</c> — продан, <c>false</c> — этого экземпляра нет в рюкзаке, ничего не изменилось.</returns>
    /// <exception cref="ArgumentNullException">Аргумент равен <c>null</c>.</exception>
    /// <exception cref="OverflowException">Золото не помещается в <c>int</c>; ничего не изменилось.</exception>
    /// <exception cref="InvalidOperationException">Подписчик кошелька убрал предмет из рюкзака во время продажи.</exception>
    public bool Sell(ItemInstance item, Wallet wallet, Backpack backpack)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(wallet);
        ArgumentNullException.ThrowIfNull(backpack);

        if (!backpack.Contains(item))
            return false;

        // Сперва золото: если сумма переполнится, Add бросит до любых изменений.
        wallet.Add(SellPrice(item));
        if (!backpack.Remove(item))
            throw new InvalidOperationException("Предмет пропал из рюкзака во время продажи: состояние изменили подписчики.");
        return true;
    }

    private int IndexOf(ItemInstance item) => _stock.FindIndex(x => ReferenceEquals(x, item));
}
