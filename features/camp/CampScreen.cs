using System;
using System.Globalization;
using Game.App;
using Game.Core.Progression;
using Game.Items;
using Game.Run;
using Game.Shared;
using Godot;

namespace Game.Camp;

/// <summary>
/// Лагерь (PLAN.md, шаг 10; DESIGN.md, 9–10): вкладки «Снаряжение», «Характеристики», «Магазин», выбор ступени
/// сложности, переходы в заход и в главное меню, строка состояния сохранения.
/// <para>
/// Корневой скрипт экрана и его презентер (CLAUDE.md, «Интерфейс»). Модель — профиль героя из автозагрузки
/// <see cref="Session"/>; экраны вкладок получают его через <c>Setup</c> и сообщают об изменениях сигналами,
/// а лагерь по каждому такому сигналу сохраняет игру (<see cref="Session.Save"/>). Ещё одно сохранение — при входе
/// в лагерь: так прогресс захода попадает на диск при возврате (DESIGN.md, 10).
/// </para>
/// <para>
/// Шаг 12: звук через автозагрузку <see cref="Sound"/> — фоновая музыка меню и лагеря, покупка и продажа по сигналам
/// магазина, перенос предмета по сигналам экрана экипировки. Щелчки кнопок автозагрузка слушает сама.
/// </para>
/// </summary>
public partial class CampScreen : Control
{
    /// <summary>Уровень, на который ведёт «В заход». Уровень пока один.</summary>
    [Export] private LevelDef _level = null!;

    /// <summary>Названия баз и бонусов для подсказки предметов.</summary>
    [Export] private ItemDatabaseDef _itemDatabase = null!;

    [ExportGroup("Узлы")]
    [Export] private TabContainer _tabs = null!;
    [Export] private InventoryScreen _inventory = null!;
    [Export] private StatsScreen _stats = null!;
    [Export] private ShopScreen _shop = null!;
    [Export] private OptionButton _tierSelect = null!;
    [Export] private Button _runButton = null!;
    [Export] private Button _menuButton = null!;
    [Export] private Label _status = null!;

    // Тексты. Значения записаны в camp_screen.tscn; {0} — подстановка string.Format.
    [ExportGroup("Тексты")]
    /// <summary>
    /// Пункт списка ступеней: {0} — номер ступени, {1}, {2}, {3}, {4} — множители здоровья и урона врагов, опыта
    /// и золота из правил ступеней (числа уже с запятой: «1,4»).
    /// </summary>
    [Export] private string _tierFormat = "";
    /// <summary>Сохранить не удалось: {0} — текст ошибки Session.</summary>
    [Export] private string _saveFailedFormat = "";

    private Session _session = null!;
    private SceneRouter _router = null!;
    // Автозагрузка звука; null — её нет (проверочное дерево), тогда лагерь без звука.
    private Sound? _sound;

    // Кадр, в котором уже прозвучал перенос предмета: одно действие (надеть из рюкзака) шлёт два сигнала.
    private ulong _itemMoveSoundFrame = ulong.MaxValue;

    // Сохранение уже стоит в очереди на конец кадра: одно действие игрока может прислать несколько сигналов
    // (надеть предмет из рюкзака — EquipmentChanged и BackpackChanged), а файл пишется один раз.
    private bool _saveQueued;

    // Вкладка, открытая до последнего переключения: уход с характеристик сбрасывает черновик раскладки.
    private int _currentTab;

    /// <summary>Текст строки состояния; пусто — всё сохранено. Для проверок скриптом.</summary>
    public string StatusText => _status.Visible ? _status.Text : "";

    /// <summary>Сколько ступеней в списке выбора. Для проверок скриптом.</summary>
    public int TierCount => _tierSelect.ItemCount;

    public override void _Ready()
    {
        _session = GetNode<Session>(Session.AutoloadPath);
        _router = GetNode<SceneRouter>(SceneRouter.AutoloadPath);
        _sound = GetNodeOrNull<Sound>(Sound.AutoloadPath);
        // Тот же трек, что в меню: из меню в лагерь он не перезапускается.
        _sound?.PlayMusic(SoundIds.MusicMenu);

        HeroProfile profile = _session.Profile;
        RestockShopIfDue(profile);
        var texts = new ItemDatabaseTexts(_itemDatabase);
        _inventory.Setup(profile, texts);
        _stats.Setup(profile);
        SetupShop(profile, texts);

        // Экраны вкладок и кнопки — дети лагеря и живут столько же: отписка не нужна.
        _inventory.EquipmentChanged += QueueSave;
        _inventory.BackpackChanged += QueueSave;
        _inventory.EquipmentChanged += PlayItemMoveSound;
        _inventory.BackpackChanged += PlayItemMoveSound;
        _stats.AllocationApplied += OnAllocationApplied;
        _tabs.TabChanged += OnTabChanged;
        _tierSelect.ItemSelected += OnTierSelected;
        _runButton.Pressed += OnRunPressed;
        _menuButton.Pressed += OnMenuPressed;

        _currentTab = _tabs.CurrentTab;
        FillTiers(profile);

        // Вход в лагерь — в том числе возврат из захода: сохранение автоматическое (DESIGN.md, 10).
        // Новый ассортимент магазина уже в профиле и попадает в файл этой же записью.
        SaveProfile();
        _runButton.GrabFocus();
    }

    // Ассортимент обновляется после каждого захода (флаг Session.ShopRestockDue ставит корень захода) и заполняется,
    // если пуст: новая игра или файл, записанный до появления магазина. Генератор общий на всю игру (Session.ShopRandom).
    private void RestockShopIfDue(HeroProfile profile)
    {
        if (profile.Shop is not null && (_session.ShopRestockDue || profile.Shop.Stock.Count == 0))
            profile.RestockShop(new ShopStockSource(_itemDatabase.BaseSpecs(), _itemDatabase.AffixesFor), _session.ShopRandom);
        _session.ShopRestockDue = false;
    }

    // Экран магазина. Профиль без магазина (правила профиля без него) экран не примет — Setup бросит
    // ArgumentException, поэтому вкладка «Магазин» тогда скрыта и подключать её нечего.
    private void SetupShop(HeroProfile profile, ItemDatabaseTexts texts)
    {
        if (profile.Shop is null)
        {
            _tabs.SetTabHidden(_tabs.GetTabIdxFromControl(_shop), true);
            GD.PushWarning($"{Name}: в профиле нет магазина, вкладка «Магазин» скрыта.");
            return;
        }

        _shop.Setup(profile, texts);
        // Экран — ребёнок лагеря и живёт столько же: отписка не нужна.
        _shop.ItemBought += OnShopTraded;
        _shop.ItemSold += OnShopTraded;
        _shop.ItemBought += price => _sound?.Play(SoundIds.ShopBuy);
        _shop.ItemSold += price => _sound?.Play(SoundIds.ShopSell);
    }

    // Множитель ступени для подписи: до двух знаков после запятой, без лишних нулей (1,4; 1,25; 2).
    // Не ItemTextFormat.Number: тот округляет до одного знака, и 1,25 показался бы как 1,3.
    // Формат "0.##" — как "%g" в printf с ограничением в два знака; InvariantCulture даёт точку, её меняем на запятую.
    private static string Multiplier(float value)
        => MathF.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture)
            .Replace('.', ',');

    // Список открытых ступеней уровня. Выбранной становится прежний выбор, если он был на этом уровне,
    // иначе высшая открытая ступень.
    private void FillTiers(HeroProfile profile)
    {
        int highest = profile.Tiers.HighestUnlocked(_level.Id);
        _tierSelect.Clear();
        for (int tier = 1; tier <= highest; tier++)
        {
            TierSpec spec = profile.Tiers.Rules.Tier(tier);
            _tierSelect.AddItem(string.Format(_tierFormat, tier, Multiplier(spec.EnemyHealthMultiplier),
                Multiplier(spec.EnemyDamageMultiplier), Multiplier(spec.ExperienceMultiplier), Multiplier(spec.GoldMultiplier)), tier);
        }

        int wanted = _session.SelectedLevelId == _level.Id && profile.Tiers.IsUnlocked(_level.Id, _session.SelectedTier)
            ? _session.SelectedTier
            : highest;
        // Select не шлёт ItemSelected: выбор в Session ставим сами.
        _tierSelect.Select(_tierSelect.GetItemIndex(wanted));
        SelectTier(wanted);
    }

    private void OnTierSelected(long index) => SelectTier(_tierSelect.GetItemId((int)index));

    private void SelectTier(int tier)
    {
        if (!_session.TrySelectRun(_level.Id, tier))
            GD.PushError($"{Name}: ступень {tier} уровня {_level.Id} не открыта, выбор не изменён.");
    }

    private void OnAllocationApplied(int points) => QueueSave();

    // Покупка и продажа уже изменили золото и рюкзак профиля; экран экипировки перерисуется по событиям Core сам.
    private void OnShopTraded(int price) => QueueSave();

    // Предмет надет, снят или переставлен. Звучит один раз за кадр: EquipmentChanged и BackpackChanged одного действия
    // приходят подряд. Engine.GetProcessFrames — номер кадра, как счётчик кадров главного цикла.
    private void PlayItemMoveSound()
    {
        ulong frame = Engine.GetProcessFrames();
        if (_itemMoveSoundFrame == frame)
            return;
        _itemMoveSoundFrame = frame;
        _sound?.Play(SoundIds.ItemMove);
    }

    private void QueueSave()
    {
        if (_saveQueued)
            return;
        _saveQueued = true;
        // Отложенный вызов выполнится в конце кадра, раньше смены сцены, которую попросят позже в том же кадре:
        // очередь отложенных вызовов идёт по порядку.
        CallDeferred(MethodName.SaveProfile);
    }

    // Сохраняет профиль; при ошибке показывает её в строке состояния, игра продолжается.
    private void SaveProfile()
    {
        _saveQueued = false;
        bool saved = _session.Save();
        _status.Text = saved ? "" : string.Format(_saveFailedFormat, _session.LastSaveError);
        _status.Visible = !saved;
    }

    private void OnTabChanged(long tab)
    {
        // Неприменённая раскладка очков не переживает ухода с вкладки: вернувшись, игрок видит профиль как есть.
        if (_tabs.GetTabControl(_currentTab) == _stats && _tabs.GetTabControl((int)tab) != _stats)
            _stats.DiscardDraft();
        _currentTab = (int)tab;
    }

    private void OnRunPressed()
    {
        _stats.DiscardDraft();
        _router.GoToRun();
    }

    private void OnMenuPressed()
    {
        _stats.DiscardDraft();
        _router.GoToMainMenu();
    }
}
