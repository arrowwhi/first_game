using System;
using System.Collections.Generic;
using System.Globalization;
using Game.App;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Items;
using Game.Menu;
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
/// Шаг 13 (DESIGN.md, 6.6): список классов в верхней строке. Выбор другого класса спрашивает подтверждение, затем
/// <see cref="HeroProfile.TryChangeClass"/>; отказ (нет места в рюкзаке) пишется в строке состояния, удача
/// сохраняет игру. Вкладки перерисовываются сами по <see cref="HeroProfile.ClassChanged"/>.
/// Шаг 12: звук через автозагрузку <see cref="Sound"/> — фоновая музыка меню и лагеря, покупка и продажа по сигналам
/// магазина, перенос предмета по сигналам экрана экипировки. Щелчки кнопок автозагрузка слушает сама.
/// </para>
/// <para>
/// Подсказки новичку (DESIGN.md, 11): под вкладками одна-две строки о текущей вкладке и строка о классе и ступени.
/// Тексты — в camp_screen.tscn; числа берутся из данных: доля цены продажи — из правил цен магазина, что даёт каждая
/// основная характеристика — из правил характеристик профиля. Галочка «Подсказки управления»
/// (<see cref="GameSettings.ControlHints"/>) прячет их; лагерь читает её сам при входе и после настроек.
/// </para>
/// <para>
/// Кнопка «Настройки» открывает тот же экран настроек (<see cref="SettingsScreen"/>), что в меню и в паузе, поверх
/// лагеря. Пока он открыт, содержимое лагеря скрыто: Tab ходит только по настройкам, Enter не нажмёт кнопку лагеря.
/// Esc или «Назад» закрывают экран (настройки пишутся в файл, если менялись), фокус возвращается на «Настройки».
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
    [Export] private OptionButton _classSelect = null!;
    [Export] private Control _classConfirmPanel = null!;
    [Export] private Label _classConfirmText = null!;
    [Export] private Button _classConfirmButton = null!;
    [Export] private Button _classCancelButton = null!;
    [Export] private Button _settingsButton = null!;
    [Export] private SettingsScreen _settings = null!;
    /// <summary>Верхняя строка, вкладки, подсказки и строка состояния: скрываются, пока открыты настройки.</summary>
    [Export] private Control _layout = null!;
    /// <summary>Блок подсказок под вкладками: прячется галочкой «Подсказки управления».</summary>
    [Export] private Control _hints = null!;
    [Export] private Label _inventoryHint = null!;
    [Export] private Label _statsHint = null!;
    /// <summary>Что дают основные характеристики: {0} — список по <see cref="_primaryEffectFormat"/>.</summary>
    [Export] private Label _statsEffectsHint = null!;
    /// <summary>Продажа и обновление магазина: {0} — доля цены продажи в процентах.</summary>
    [Export] private Label _shopHint = null!;
    [Export] private Label _campHint = null!;

    // Тексты. Значения записаны в camp_screen.tscn; {0} — подстановка string.Format.
    [ExportGroup("Тексты")]
    /// <summary>
    /// Пункт списка ступеней: {0} — номер ступени, {1}, {2}, {3}, {4} — множители здоровья и урона врагов, опыта
    /// и золота из правил ступеней (числа уже с запятой: «1,4»).
    /// </summary>
    [Export] private string _tierFormat = "";
    /// <summary>Сохранить не удалось: {0} — текст ошибки Session.</summary>
    [Export] private string _saveFailedFormat = "";
    /// <summary>Вопрос перед сменой класса: {0} — название класса.</summary>
    [Export] private string _classConfirmFormat = "";
    /// <summary>Смена класса не прошла, нет места в рюкзаке: {0} — сколько свободных ячеек нужно.</summary>
    [Export] private string _classBackpackFullFormat = "";
    /// <summary>Отказ смены: выбран тот же класс.</summary>
    [Export] private string _classSameText = "";
    /// <summary>Отказ смены: класса нет в правилах профиля; {0} — что выбрано.</summary>
    [Export] private string _classUnknownFormat = "";
    /// <summary>Одна основная в подсказке: {0} — её название, {1} — производные, которые от неё растут.</summary>
    [Export] private string _primaryEffectFormat = "";
    /// <summary>Разделитель основных в подсказке характеристик.</summary>
    [Export] private string _primaryEffectSeparator = "";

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

    // Класс, на который игрок хочет сменить; спрашивается подтверждение. null — вопроса нет.
    private HeroClass? _pendingClass;

    /// <summary>Текст строки состояния; пусто — всё сохранено. Для проверок скриптом.</summary>
    public string StatusText => _status.Visible ? _status.Text : "";

    /// <summary>Сколько ступеней в списке выбора. Для проверок скриптом.</summary>
    public int TierCount => _tierSelect.ItemCount;

    /// <summary>Список классов в верхней строке: id пункта — число <see cref="HeroClass"/>. Для проверок скриптом.</summary>
    public OptionButton ClassSelect => _classSelect;

    /// <summary>Показан ли вопрос о смене класса. Для проверок скриптом.</summary>
    public bool IsClassConfirmVisible => _classConfirmPanel.Visible;

    /// <summary>Текст вопроса о смене класса. Для проверок скриптом.</summary>
    public string ClassConfirmText => _classConfirmText.Text;

    /// <summary>Кнопки вопроса о смене класса. Для проверок скриптом.</summary>
    public Button ClassConfirmButton => _classConfirmButton;

    public Button ClassCancelButton => _classCancelButton;

    /// <summary>Кнопка «Настройки» и экран настроек. Для проверок скриптом.</summary>
    public Button SettingsButton => _settingsButton;

    public SettingsScreen Settings => _settings;

    /// <summary>Видны ли подсказки под вкладками. Для проверок скриптом.</summary>
    public bool AreHintsVisible => _hints.Visible;

    /// <summary>Видимые строки подсказок через перевод строки; пусто — подсказки скрыты. Для проверок скриптом.</summary>
    public string HintsText
    {
        get
        {
            if (!_hints.Visible)
                return "";
            var lines = new List<string>();
            foreach (Label label in HintLabels())
            {
                if (label.Visible)
                    lines.Add(label.Text);
            }
            return string.Join("\n", lines);
        }
    }

    public override void _Ready()
    {
        // Галочку подсказок лагерь читает сам. Обычно настройки уже прочитаны меню; повторный вызов ничего не делает.
        GameSettings.EnsureLoaded();
        _session = GetNode<Session>(Session.AutoloadPath);
        _router = GetNode<SceneRouter>(SceneRouter.AutoloadPath);
        _sound = GetNodeOrNull<Sound>(Sound.AutoloadPath);
        // Тот же трек, что в меню: из меню в лагерь он не перезапускается.
        _sound?.PlayMusic(SoundIds.MusicMenu);

        HeroProfile profile = _session.Profile;
        RestockShopIfDue(profile);
        // Названия классов для подсказки и строки отказа — из данных классов (HeroClassDef.DisplayName).
        var texts = new ItemDatabaseTexts(_itemDatabase, _session.Classes);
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
        _classSelect.ItemSelected += OnClassSelected;
        _classConfirmButton.Pressed += OnClassConfirmPressed;
        _classCancelButton.Pressed += OnClassCancelPressed;
        _settingsButton.Pressed += OnSettingsPressed;
        _settings.Closed += OnSettingsClosed;
        _settings.GameplaySettingsChanged += UpdateHints;

        _currentTab = _tabs.CurrentTab;
        _classConfirmPanel.Visible = false;
        FillTiers(profile);
        FillClasses(profile);
        FillHints(profile);
        UpdateHints();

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

    // Классы в порядке данных; выбран текущий класс героя.
    private void FillClasses(HeroProfile profile)
    {
        _classSelect.Clear();
        foreach (HeroClassDef def in _session.Classes)
        {
            if (def != null)
                _classSelect.AddItem(def.Title, (int)def.Class);
        }

        SelectCurrentClass(profile);
    }

    // Select не шлёт ItemSelected: возврат списка к текущему классу не запускает смену.
    private void SelectCurrentClass(HeroProfile profile) =>
        _classSelect.Select(_classSelect.GetItemIndex((int)profile.Class));

    private void OnClassSelected(long index)
    {
        var target = (HeroClass)_classSelect.GetItemId((int)index);
        HeroProfile profile = _session.Profile;
        if (target == profile.Class)
            return;

        _pendingClass = target;
        string name = _session.FindClass(target)?.Title ?? target.ToString();
        _classConfirmText.Text = string.Format(_classConfirmFormat, name);
        _classConfirmPanel.Visible = true;
        _classCancelButton.GrabFocus();
    }

    private void OnClassConfirmPressed()
    {
        _classConfirmPanel.Visible = false;
        if (_pendingClass is not { } target)
            return;
        _pendingClass = null;

        HeroProfile profile = _session.Profile;
        int needed = profile.ClassChangeSpaceNeeded(target);
        _stats.DiscardDraft();
        ClassChangeResult result = profile.TryChangeClass(target, _session.Catalog);
        SelectCurrentClass(profile);
        if (result == ClassChangeResult.Changed)
        {
            // Смена класса — действие игрока, как надеть предмет: игра сохраняется сразу. Оружие и щит переложены,
            // поэтому звук тот же, что у переноса предмета (экран экипировки при смене класса сигналов не шлёт).
            SaveProfile();
            _sound?.Play(SoundIds.ItemMove);
            return;
        }

        _status.Text = result switch
        {
            ClassChangeResult.BackpackFull => string.Format(_classBackpackFullFormat, needed),
            ClassChangeResult.SameClass => _classSameText,
            _ => string.Format(_classUnknownFormat, target),
        };
        _status.Visible = true;
    }

    private void OnClassCancelPressed()
    {
        _classConfirmPanel.Visible = false;
        _pendingClass = null;
        SelectCurrentClass(_session.Profile);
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
        UpdateHints();
    }

    // ---------- Подсказки ----------

    // Числа подсказок из данных: доля цены продажи и связи основных характеристик с производными. Профиль за время
    // лагеря не меняется (смена класса меняет только базы характеристик, а не правила), поэтому один раз при входе.
    private void FillHints(HeroProfile profile)
    {
        if (profile.Shop is { } shop)
            _shopHint.Text = string.Format(_shopHint.Text, Mathf.RoundToInt(shop.Prices.SellFraction * 100f));

        StatRules rules = profile.Stats.Rules;
        var parts = new List<string>();
        foreach (StatId primary in Enum.GetValues<StatId>())
        {
            if (!primary.IsPrimary())
                continue;
            IReadOnlyList<StatId> derived = rules.DerivedFrom(primary);
            if (derived.Count == 0)
                continue;
            var names = new List<string>();
            foreach (StatId id in derived)
                names.Add(LowerFirst(ItemTextFormat.StatName(id)));
            parts.Add(string.Format(_primaryEffectFormat, ItemTextFormat.StatName(primary), string.Join(", ", names)));
        }
        _statsEffectsHint.Text = string.Format(_statsEffectsHint.Text, string.Join(_primaryEffectSeparator, parts));
        // Без связей (правила без основных) строке нечего сказать.
        _hasStatsEffects = parts.Count > 0;
    }

    // Есть ли что сказать строке «что дают основные характеристики».
    private bool _hasStatsEffects;

    // «Урон ближнего боя» → «урон ближнего боя»: название внутри фразы. ToLowerInvariant знает и кириллицу.
    private static string LowerFirst(string text) =>
        text.Length == 0 ? text : char.ToLowerInvariant(text[0]) + text[1..];

    // Видна строка текущей вкладки и общая строка о классе и ступени; галочка в настройках прячет все.
    private void UpdateHints()
    {
        _hints.Visible = GameSettings.ControlHints;
        Control current = _tabs.GetCurrentTabControl();
        _inventoryHint.Visible = current == _inventory;
        _statsHint.Visible = current == _stats;
        _statsEffectsHint.Visible = current == _stats && _hasStatsEffects;
        _shopHint.Visible = current == _shop;
        _campHint.Visible = true;
    }

    private Label[] HintLabels() => new[] { _inventoryHint, _statsHint, _statsEffectsHint, _shopHint, _campHint };

    // ---------- Настройки ----------

    // Пока открыт экран настроек, лагерь скрыт: фокус не уйдёт на его кнопки (урок главного меню).
    private void OnSettingsPressed()
    {
        _layout.Visible = false;
        _settings.Open();
    }

    private void OnSettingsClosed()
    {
        _layout.Visible = true;
        UpdateHints();
        _settingsButton.GrabFocus();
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
