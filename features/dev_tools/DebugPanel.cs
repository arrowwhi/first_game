using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Items;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Отладочная панель характеристик: базы основных с кнопками «−»/«+», итоги всех характеристик,
/// урон последнего удара и выбор оружия в двух слотах героя. Показывается и прячется действием toggle_debug_panel
/// (F3 или `), игру на паузу не ставит.
/// По MVP панель — вид и презентер, модель — StatsComponent и герой (сигналы DamageDealt и WeaponsChanged,
/// метод SetWeaponInSlot). Игра о панели не знает.
/// Характеристики — компонент из shared/, поэтому подключаются к любому существу; удары — только героя.
/// <para>
/// Второе окно панели — предметы профиля (<see cref="SetupProfile"/>): создать предмет (база, редкость, уровень)
/// генератором Core или именной предмет по Id (<see cref="NamedItemSpec.Create"/>) и надеть его или положить в рюкзак,
/// снять предмет из места в рюкзак, надеть из рюкзака первый подходящий. Модель здесь — профиль (объекты Core); героя панель не трогает: его пересчитывает связка с профилем.
/// Выбор оружия в слотах выше меняет только героя, не профиль: это отладка оружия, а не экипировка.
/// </para>
/// </summary>
public partial class DebugPanel : CanvasLayer
{
    // Подключение в редакторе. Можно оставить пустым и вызвать Setup из кода.
    [Export] private StatsComponent? _stats;

    /// <summary>
    /// Герой, чьи удары показывать в строке «Последний удар»: сигнал Hero.DamageDealt — любое оружие героя,
    /// меч и снаряды. Можно не задавать.
    /// </summary>
    [Export] private Hero? _hero;

    /// <summary>На сколько кнопки «−»/«+» меняют базу основной характеристики.</summary>
    [Export] private float _primaryStep = 1f;

    /// <summary>
    /// Из чего выбирать оружие в слотах героя: явный список ресурсов (CLAUDE.md, «Данные», п. 5), а не папка.
    /// Первый пункт списка выбора всегда «пусто».
    /// </summary>
    [Export] private Godot.Collections.Array<WeaponDef> _weaponChoices = new();

    // Подписи строк. Характеристика без подписи показывается именем перечисления.
    // Инициализатор словаря { [ключ] = значение } — как список инициализации std::map в C++.
    private static readonly Dictionary<StatId, string> DisplayNames = new()
    {
        [StatId.Strength] = "Сила",
        [StatId.Agility] = "Ловкость",
        [StatId.Intelligence] = "Интеллект",
        [StatId.Endurance] = "Выносливость",
        [StatId.MaxHealth] = "Здоровье",
        [StatId.HealthRegen] = "Восст. здоровья",
        [StatId.MaxMana] = "Мана",
        [StatId.ManaRegen] = "Восст. маны",
        [StatId.Armor] = "Броня",
        [StatId.MoveSpeed] = "Скорость бега",
        [StatId.AttackSpeed] = "Скорость атаки",
        [StatId.CritChance] = "Шанс крита",
        [StatId.MeleePower] = "Сила ближнего боя",
        [StatId.RangedPower] = "Сила дальнего боя",
        [StatId.MagicPower] = "Сила магии",
        [StatId.ShieldDurability] = "Прочность щита",
        [StatId.BarrierCapacity] = "Прочность барьера",
        [StatId.ExtraLives] = "Доп. жизни",
        [StatId.DamageBonus] = "Бонус к урону",
    };

    // Характеристики-доли (0,25 = 25%): показываются процентами.
    private static readonly HashSet<StatId> FractionStats = new()
    {
        StatId.CritChance,
        StatId.MeleePower,
        StatId.RangedPower,
        StatId.MagicPower,
        StatId.DamageBonus,
    };

    // Десятичная запятая без зависимости от языка системы: «23,24», а не «23.24».
    private static readonly NumberFormatInfo Numbers = new() { NumberDecimalSeparator = "," };

    private const string NoValue = "—";
    private const string LastHitPrefix = "Последний удар: ";
    private const string CriticalSuffix = " (крит)";
    private const string TotalPrefix = "итог ";
    private const string SlotPrefix = "Слот ";
    private const string EmptyChoice = "пусто";
    private const string ActiveMark = "в руках";

    // Ширина кнопок «−»/«+»: узкие и одинаковые, чтобы столбец чисел не прыгал.
    private const float StepButtonWidth = 28f;

    // ---------- Предметы профиля: поля ----------

    /// <summary>Зерно генератора отладочных предметов. 0 — случайное при каждом запуске.</summary>
    [Export] private int _itemSeed;

    /// <summary>Наибольший уровень в поле «ур.». Только ограничение поля ввода.</summary>
    [Export] private int _maxItemLevel = 50;

    private HeroProfile? _profile;
    private ItemDatabaseDef? _database;
    private ItemDatabaseTexts? _texts;
    private Random? _itemRng;
    private Control _itemsPanel = null!;
    private OptionButton _baseChoice = null!;
    private OptionButton _namedChoice = null!;
    private OptionButton _rarityChoice = null!;
    private SpinBox _levelSpin = null!;
    private OptionButton _targetChoice = null!;
    private OptionButton _slotChoice = null!;
    private Label _itemStatus = null!;

    // Куда класть созданный предмет: пункты списка «Куда».
    private const int TargetSlot1 = 0;
    private const int TargetSlot2 = 1;
    private const int TargetBackpack = 2;

    private Control _panel = null!;
    private VBoxContainer _primaryRows = null!;
    private VBoxContainer _derivedRows = null!;
    private Label _lastHitLabel = null!;
    private Control _lastHitSeparator = null!;
    private Control _weaponsSeparator = null!;
    private Control _weaponsHeader = null!;
    private VBoxContainer _weaponRows = null!;

    // Список выбора оружия и метка «в руках» для каждого слота героя.
    private OptionButton[] _weaponChoiceButtons = System.Array.Empty<OptionButton>();
    private Label[] _activeMarks = System.Array.Empty<Label>();

    // Метка с числом для каждой характеристики (у основных — база): по сигналу обновляется только её строка.
    private readonly Dictionary<StatId, Label> _valueLabels = new();

    // Итог основной: виден, только когда модификаторы делают его отличным от базы.
    private readonly Dictionary<StatId, Label> _totalLabels = new();

    // Модели, на чьи сигналы панель подписана прямо сейчас. Отдельно от _stats и _hero: после выхода
    // из дерева подписок нет, а _stats и _hero помнят, к чему привязаться при возвращении (как в HudRoot).
    private StatsComponent? _boundStats;
    private Hero? _boundHero;

    // Герой, чей удар сейчас в строке «Последний удар». Переживает отписку при выходе из дерева:
    // вернувшись с тем же героем, панель строку не сбрасывает.
    private Hero? _lastHitSource;

    /// <summary>Открыта ли панель.</summary>
    public bool IsOpen => IsNodeReady() && _panel.Visible;

    /// <summary>
    /// Подключает характеристики и (если есть) героя, чьи удары показывать, из кода. Можно вызывать и до
    /// добавления в дерево, и после, и повторно: от прежних моделей панель отпишется.
    /// </summary>
    public void Setup(StatsComponent stats, Hero? hero)
    {
        _stats = stats;
        _hero = hero;

        // До _Ready строки ещё не созданы: только запоминаем, _Ready привяжет сам.
        if (IsNodeReady())
            BindModels();
    }

    /// <summary>
    /// Подключает профиль и базу предметов для окна «Предметы профиля». Можно вызывать и до добавления в дерево,
    /// и после, и повторно. Без профиля окно не показывается.
    /// </summary>
    public void SetupProfile(HeroProfile profile, ItemDatabaseDef database)
    {
        _profile = profile;
        _database = database;
        _texts = new ItemDatabaseTexts(database);
        if (IsNodeReady())
            FillBaseChoices();
    }

    public override void _Ready()
    {
        // % — поиск по уникальному имени внутри этой сцены.
        _panel = GetNode<Control>("%Panel");
        _itemsPanel = GetNode<Control>("%ItemsPanel");
        _itemsPanel.Visible = false;
        BuildItemRows(GetNode<VBoxContainer>("%ItemRows"));
        FillBaseChoices();
        _primaryRows = GetNode<VBoxContainer>("%PrimaryRows");
        _derivedRows = GetNode<VBoxContainer>("%DerivedRows");
        _lastHitLabel = GetNode<Label>("%LastHitLabel");
        _lastHitSeparator = GetNode<Control>("%LastHitSeparator");
        _weaponsSeparator = GetNode<Control>("%WeaponsSeparator");
        _weaponsHeader = GetNode<Control>("%WeaponsHeader");
        _weaponRows = GetNode<VBoxContainer>("%WeaponRows");

        _panel.Visible = false;
        BuildRows();
        BuildWeaponRows();
        BindModels();
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: _Ready второй раз не вызывается, а подписки сняты в _ExitTree.
        if (IsNodeReady())
            BindModels();
    }

    public override void _ExitTree()
    {
        // Панель может жить меньше героя (её убирают из дерева): подписки на его сигналы снимаем здесь.
        UnbindStats();
        UnbindHero();
    }

    // _Input, а не _UnhandledInput: _Input получает событие раньше интерфейса, и кнопка в фокусе
    // или другой элемент интерфейса не перехватят переключение. Исключение — поле ввода текста, см. ниже.
    public override void _Input(InputEvent @event)
    {
        // Без повторов от зажатой клавиши: одно нажатие — одно переключение.
        if (!@event.IsActionPressed(InputActions.ToggleDebugPanel))
            return;

        // ` — та же физическая клавиша, что «ё»: в поле ввода текста она должна печататься, а не переключать панель.
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit)
            return;

        SetOpen(!_panel.Visible);
        GetViewport().SetInputAsHandled();
    }

    private void SetOpen(bool open)
    {
        _panel.Visible = open;
        _itemsPanel.Visible = open && _profile != null;

        // Setup характеристик сигнала не шлёт, а пока панель была закрыта, модель могли подменить:
        // при открытии перечитываем всё целиком.
        if (open)
            RefreshAll();
    }

    // ---------- Строки ----------

    private void BuildRows()
    {
        // Enum.GetValues<T> — все значения перечисления по возрастанию чисел; в C++ такого нет, нужен ручной список.
        foreach (StatId id in Enum.GetValues<StatId>())
        {
            if (id.IsPrimary())
                _primaryRows.AddChild(CreatePrimaryRow(id));
            else
                _derivedRows.AddChild(CreateDerivedRow(id));
        }
    }

    // Строка основной: подпись, база, итог (если отличается), «−», «+».
    // Имена узлов (Strength/Base/Total/Minus/Plus) — для проверок из GDScript.
    private HBoxContainer CreatePrimaryRow(StatId id)
    {
        HBoxContainer row = CreateRow(id, "Base");
        var total = new Label { Name = "Total", Visible = false };
        row.AddChild(total);
        _totalLabels[id] = total;
        row.AddChild(CreateStepButton("Minus", "−", id, -1f));
        row.AddChild(CreateStepButton("Plus", "+", id, +1f));
        return row;
    }

    // Строка производной: подпись и итог (узлы Name/Value).
    private HBoxContainer CreateDerivedRow(StatId id) => CreateRow(id, "Value");

    private HBoxContainer CreateRow(StatId id, string valueNodeName)
    {
        // Инициализатор объекта { Свойство = ... } — присваивания сразу после конструктора, как designated initializers в C++20.
        var row = new HBoxContainer { Name = id.ToString() };

        var name = new Label
        {
            Name = "Name",
            Text = DisplayNames.GetValueOrDefault(id, id.ToString()),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        var value = new Label
        {
            Name = valueNodeName,
            Text = NoValue,
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        row.AddChild(name);
        row.AddChild(value);
        _valueLabels[id] = value;
        return row;
    }

    private Button CreateStepButton(string nodeName, string text, StatId id, float direction)
    {
        var button = new Button
        {
            Name = nodeName,
            Text = text,
            // Без фокуса: кнопка не перехватывает пробел и Enter и не остаётся «нажатой» для клавиатуры.
            FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(StepButtonWidth, 0f),
        };
        // Лямбда захватывает параметры этого вызова (у каждой кнопки свои id и direction), как [id, direction] в C++;
        // шаг читается из поля в момент нажатия.
        // Кнопка — дочерний узел панели и живёт столько же: отписка не нужна.
        button.Pressed += () => ChangePrimary(id, direction * _primaryStep);
        return button;
    }

    private void RefreshAll()
    {
        foreach (StatId id in _valueLabels.Keys)
            RefreshRow(id);
    }

    private void RefreshRow(StatId id)
    {
        if (!HasStats())
        {
            _valueLabels[id].Text = NoValue;
            if (_totalLabels.TryGetValue(id, out Label? noTotal))
                noTotal.Visible = false;
            return;
        }

        StatBlock block = _boundStats!.Block;
        float total = block.Get(id);

        // TryGetValue с out — поиск без исключения, как find() с проверкой на end() в std::map.
        if (!_totalLabels.TryGetValue(id, out Label? totalLabel))
        {
            _valueLabels[id].Text = FormatStat(id, total);
            return;
        }

        // Основная: кнопки меняют базу, поэтому крупно база; итог — рядом, только если модификаторы его сдвинули.
        float baseValue = block.GetBase(id);
        _valueLabels[id].Text = FormatStat(id, baseValue);
        totalLabel.Text = TotalPrefix + FormatStat(id, total);
        totalLabel.Visible = total != baseValue;
    }

    private static string FormatStat(StatId id, float value)
    {
        return FractionStats.Contains(id)
            ? FormatNumber(value * 100f) + "%"
            : FormatNumber(value);
    }

    // Не больше двух знаков после запятой, без хвостовых нулей: 10, 1,1, 23,24.
    private static string FormatNumber(float value) => value.ToString("0.##", Numbers);

    // ---------- Оружие ----------

    // Строка слота: подпись «Слот N», список выбора (узел Choice), метка «в руках» (узел Active).
    // Имена узлов (Slot1/Choice/Active) — для проверок из GDScript.
    private void BuildWeaponRows()
    {
        _weaponChoiceButtons = new OptionButton[Hero.SlotCount];
        _activeMarks = new Label[Hero.SlotCount];
        for (int slot = 0; slot < Hero.SlotCount; slot++)
        {
            var row = new HBoxContainer { Name = $"Slot{slot + 1}" };
            row.AddChild(new Label { Name = "Name", Text = SlotPrefix + (slot + 1) });

            var choice = new OptionButton
            {
                Name = "Choice",
                FocusMode = Control.FocusModeEnum.None,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            choice.AddItem(EmptyChoice);
            foreach (WeaponDef def in _weaponChoices)
                choice.AddItem(string.IsNullOrEmpty(def.DisplayName) ? def.Id : def.DisplayName);
            // Лямбда захватывает переменную, а не значение (как [&] в C++), а переменная цикла for одна на все проходы:
            // без копии slotIndex обе лямбды увидели бы последнее значение slot.
            int slotIndex = slot;
            // Список — дочерний узел панели и живёт столько же: отписка не нужна.
            choice.ItemSelected += index => OnWeaponChosen(slotIndex, (int)index);
            row.AddChild(choice);

            var active = new Label { Name = "Active", Text = ActiveMark, Visible = false };
            row.AddChild(active);

            _weaponRows.AddChild(row);
            _weaponChoiceButtons[slot] = choice;
            _activeMarks[slot] = active;
        }
    }

    private void OnWeaponChosen(int slot, int index)
    {
        if (_boundHero == null || !IsInstanceValid(_boundHero))
            return;

        // Пункт 0 — «пусто», дальше по порядку _weaponChoices. Список обновит сигнал WeaponsChanged героя.
        WeaponDef? def = index >= 1 && index <= _weaponChoices.Count ? _weaponChoices[index - 1] : null;
        _boundHero.SetWeaponInSlot(slot, def);
    }

    // Выбор в списках и метка «в руках» — по герою. Select не шлёт ItemSelected, поэтому цикла нет.
    private void RefreshWeapons()
    {
        bool hasHero = _boundHero != null && IsInstanceValid(_boundHero);
        for (int slot = 0; slot < _weaponChoiceButtons.Length; slot++)
        {
            WeaponDef? def = hasHero ? _boundHero!.GetWeapon(slot)?.Def : null;
            // Пункт 0 — пустой слот. Оружие не из списка (например, тестовое) — без выбранного пункта (−1).
            int index = 0;
            if (def != null)
            {
                int found = _weaponChoices.IndexOf(def);
                index = found >= 0 ? found + 1 : -1;
            }
            _weaponChoiceButtons[slot].Select(index);
            _activeMarks[slot].Visible = hasHero && _boundHero!.Weapon != null && _boundHero.ActiveSlot == slot;
        }
    }

    // ---------- Предметы профиля ----------

    // Три строки команд и строка итога. Имена узлов (Base, Rarity, Level, Target, Create, Slot, Unequip, EquipFirst,
    // Status) — для проверок из GDScript.
    private void BuildItemRows(VBoxContainer rows)
    {
        var createRow = new HBoxContainer { Name = "CreateRow" };
        _baseChoice = NewChoice("Base");
        _rarityChoice = NewChoice("Rarity");
        foreach (Rarity rarity in Enum.GetValues<Rarity>())
            _rarityChoice.AddItem(ItemTextFormat.RarityName(rarity));
        _levelSpin = new SpinBox
        {
            Name = "Level",
            MinValue = 1,
            MaxValue = Math.Max(1, _maxItemLevel),
            Value = 1,
            TooltipText = "Уровень предмета",
            FocusMode = Control.FocusModeEnum.None,
        };
        createRow.AddChild(_baseChoice);
        createRow.AddChild(_rarityChoice);
        createRow.AddChild(new Label { Text = "ур." });
        createRow.AddChild(_levelSpin);

        var targetRow = new HBoxContainer { Name = "TargetRow" };
        _targetChoice = NewChoice("Target");
        _targetChoice.AddItem("надеть: оружие 1");
        _targetChoice.AddItem("надеть: оружие 2");
        _targetChoice.AddItem("в рюкзак");
        targetRow.AddChild(_targetChoice);
        targetRow.AddChild(NewButton("Create", "Создать", CreateItem));

        // Именной: список из ItemDatabaseDef.NamedItems, уровень и цель — из строк выше.
        var namedRow = new HBoxContainer { Name = "NamedRow" };
        _namedChoice = NewChoice("Named");
        namedRow.AddChild(_namedChoice);
        namedRow.AddChild(NewButton("CreateNamed", "Создать именной", CreateNamedItem));

        var slotRow = new HBoxContainer { Name = "SlotRow" };
        _slotChoice = NewChoice("Slot");
        foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
            _slotChoice.AddItem(ItemTextFormat.EquipSlotName(slot));
        slotRow.AddChild(_slotChoice);
        slotRow.AddChild(NewButton("Unequip", "Снять", UnequipSelected));
        slotRow.AddChild(NewButton("EquipFirst", "Надеть из рюкзака", EquipFirstFromBackpack));

        _itemStatus = new Label { Name = "Status", Text = NoValue, AutowrapMode = TextServer.AutowrapMode.WordSmart };

        rows.AddChild(createRow);
        rows.AddChild(targetRow);
        rows.AddChild(namedRow);
        rows.AddChild(slotRow);
        rows.AddChild(_itemStatus);
    }

    private static OptionButton NewChoice(string name) => new()
    {
        Name = name,
        FocusMode = Control.FocusModeEnum.None,
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
    };

    // Action — вызываемый объект без аргументов, как std::function<void()>. Кнопка — дочерний узел панели: отписка не нужна.
    private static Button NewButton(string name, string text, Action pressed)
    {
        var button = new Button { Name = name, Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }

    // Список баз — в порядке ItemDatabaseDef.Bases (тот же порядок у BaseSpecs), именных — в порядке NamedItems
    // (тот же порядок у NamedSpecs).
    private void FillBaseChoices()
    {
        if (_baseChoice == null)
            return;
        _baseChoice.Clear();
        _namedChoice.Clear();
        if (_database == null)
            return;
        foreach (ItemBaseDef def in _database.Bases)
            _baseChoice.AddItem(string.IsNullOrEmpty(def.DisplayName) ? def.Id : def.DisplayName);
        foreach (NamedItemDef def in _database.NamedItems)
            _namedChoice.AddItem(string.IsNullOrEmpty(def.DisplayName) ? def.Id : def.DisplayName);
        if (_panel.Visible)
            _itemsPanel.Visible = _profile != null;
    }

    /// <summary>
    /// Команда «Создать» по выбранным базе, редкости, уровню и цели. Для проверок из GDScript: те же действия,
    /// что у кнопок. <paramref name="target"/>: 0 — надеть в оружие 1, 1 — в оружие 2 (не оружие — в своё место),
    /// 2 — в рюкзак. Возвращает текст итога (он же в строке Status).
    /// </summary>
    public string CreateItemCommand(int baseIndex, int rarity, int level, int target)
    {
        if (_profile == null || _database == null)
            return Report("нет профиля");
        IReadOnlyList<ItemBaseSpec> bases = _database.BaseSpecs();
        if (baseIndex < 0 || baseIndex >= bases.Count || !Enum.IsDefined((Rarity)rarity) || level < 1)
            return Report("неверная база, редкость или уровень");

        // Случайность только через свой Random с зерном (CLAUDE.md, «Слои», правило 6).
        _itemRng ??= new Random(_itemSeed != 0 ? _itemSeed : Random.Shared.Next());
        ItemBaseSpec itemBase = bases[baseIndex];
        ItemInstance item = ItemGenerator.Generate(itemBase, level, (Rarity)rarity, _database.AffixesFor(itemBase), _itemRng);
        return PlaceItem(_profile, item, target);
    }

    /// <summary>
    /// Команда «Создать именной»: именной предмет по Id (<see cref="NamedItemDef.Id"/>) уровня <paramref name="level"/>,
    /// цель — как у <see cref="CreateItemCommand"/>. Для проверок из GDScript. Возвращает текст итога.
    /// </summary>
    public string CreateNamedCommand(string namedId, int level, int target)
    {
        if (_profile == null || _database == null)
            return Report("нет профиля");
        if (level < 1)
            return Report("неверный уровень");

        // Запись Core ищется по Id в NamedSpecs: предмет собирает Core, панель только кладёт его в профиль.
        foreach (NamedItemSpec spec in _database.NamedSpecs())
        {
            if (spec.Id == namedId)
                return PlaceItem(_profile, spec.Create(level), target);
        }

        return Report($"нет именного «{namedId}»");
    }

    // Кладёт созданный предмет в профиль: в рюкзак или надевает (прежний предмет места уходит в рюкзак).
    private string PlaceItem(HeroProfile profile, ItemInstance item, int target)
    {
        string name = ItemLabel(item);

        if (target == TargetBackpack)
            return Report(profile.Backpack.TryAdd(item) ? $"в рюкзаке: {name}" : $"рюкзак полон, {name} не создан");

        EquipSlot slot = item.Slot == ItemSlot.Weapon
            ? (target == TargetSlot2 ? EquipSlot.Weapon2 : EquipSlot.Weapon1)
            : profile.Equipment.PreferredSlot(item);
        // Прежний предмет места уходит в рюкзак: проверяем место до надевания, чтобы ничего не потерять.
        if (profile.Equipment.Get(slot) != null && profile.Backpack.IsFull)
            return Report($"рюкзак полон, {name} не надет");
        if (!profile.Equipment.TryEquip(item, slot, out ItemInstance? previous))
            return Report($"{name} не надевается в {ItemTextFormat.EquipSlotName(slot)} ({profile.Equipment.CheckEquip(item, slot)})");
        if (previous != null)
            profile.Backpack.TryAdd(previous);
        return Report($"надет: {name} → {ItemTextFormat.EquipSlotName(slot)}");
    }

    /// <summary>Команда «Снять»: предмет места (число <see cref="EquipSlot"/>) в конец рюкзака. Для проверок из GDScript.</summary>
    public string UnequipCommand(int slot)
    {
        if (_profile == null || !Enum.IsDefined((EquipSlot)slot))
            return Report("нет профиля или места");
        var equipSlot = (EquipSlot)slot;
        ItemInstance? item = _profile.Equipment.Get(equipSlot);
        if (item == null)
            return Report($"{ItemTextFormat.EquipSlotName(equipSlot)}: пусто");
        return Report(ItemTransfer.UnequipToBackpack(_profile.Equipment, _profile.Backpack, equipSlot)
            ? $"снят в рюкзак: {ItemLabel(item)}"
            : "рюкзак полон, не снят");
    }

    /// <summary>
    /// Команда «Надеть из рюкзака»: первый предмет рюкзака, который подходит к месту (число <see cref="EquipSlot"/>).
    /// Для проверок из GDScript.
    /// </summary>
    public string EquipFirstCommand(int slot)
    {
        if (_profile == null || !Enum.IsDefined((EquipSlot)slot))
            return Report("нет профиля или места");
        var equipSlot = (EquipSlot)slot;
        Backpack backpack = _profile.Backpack;
        for (int i = 0; i < backpack.Count; i++)
        {
            ItemInstance item = backpack.Items[i];
            if (!equipSlot.Accepts(item.Slot))
                continue;
            return Report(ItemTransfer.EquipFromBackpack(_profile.Equipment, backpack, i, equipSlot)
                ? $"надет из рюкзака: {ItemLabel(item)} → {ItemTextFormat.EquipSlotName(equipSlot)}"
                : $"{ItemLabel(item)} не надевается");
        }

        return Report($"в рюкзаке нет предмета для места «{ItemTextFormat.EquipSlotName(equipSlot)}»");
    }

    private void CreateItem() =>
        CreateItemCommand(_baseChoice.Selected, _rarityChoice.Selected + 1, (int)_levelSpin.Value, _targetChoice.Selected);

    private void CreateNamedItem()
    {
        int index = _namedChoice.Selected;
        if (_database == null || index < 0 || index >= _database.NamedItems.Count)
        {
            Report("не выбран именной предмет");
            return;
        }

        CreateNamedCommand(_database.NamedItems[index].Id, (int)_levelSpin.Value, _targetChoice.Selected);
    }

    // Пункты списка мест идут по порядку EquipSlot, а числа EquipSlot начинаются с 1.
    private void UnequipSelected() => UnequipCommand(_slotChoice.Selected + 1);

    private void EquipFirstFromBackpack() => EquipFirstCommand(_slotChoice.Selected + 1);

    private string ItemLabel(ItemInstance item) =>
        $"{ItemTextFormat.ItemName(item, _texts)} "
        + $"({(item.IsNamed ? ItemTextFormat.NamedCaption + ", " : "")}{ItemTextFormat.RarityName(item.Rarity)}, ур. {item.Level})";

    private string Report(string text)
    {
        if (IsNodeReady())
            _itemStatus.Text = text;
        return text;
    }

    // ---------- Основные ----------

    // Правки основных при профиле: по одному Flat-модификатору на основную, источник — сама панель.
    // Базы героя при профиле ведёт HeroStatsMirror и затирает их при каждом пересчёте (предмет, очки уровня),
    // а чужие модификаторы он не трогает, поэтому правка панели переживает пересчёт.
    private readonly Dictionary<StatId, Modifier> _primaryModifiers = new();

    // Блок, на котором висят модификаторы из словаря: StatsComponent.Setup заменяет блок, и старые записи
    // к новому блоку не относятся.
    private StatBlock? _primaryModifiersBlock;

    private void ChangePrimary(StatId id, float delta)
    {
        if (!HasStats())
            return;

        if (_profile != null)
        {
            ChangePrimaryModifier(id, delta);
            return;
        }

        float current = _boundStats!.Block.GetBase(id);
        float next = Mathf.Max(current + delta, 0f);
        if (next == current)
            return;

        // Зависящие производные обновит сигнал StatsChanged. Строку самой основной перечитываем явно:
        // если модификатор держит итог на месте (×0), сигнала не будет, а база изменилась.
        _boundStats.SetPrimaryBase((int)id, next);
        RefreshRow(id);
    }

    private void ChangePrimaryModifier(StatId id, float delta)
    {
        StatBlock block = _boundStats!.Block;
        if (_primaryModifiersBlock != block)
        {
            _primaryModifiers.Clear();
            _primaryModifiersBlock = block;
        }

        float current = _primaryModifiers.TryGetValue(id, out Modifier? old) ? old.Value : 0f;
        // Как и без профиля, основная не уходит ниже нуля: прибавка не меньше −база.
        float next = Mathf.Max(current + delta, -block.GetBase(id));
        if (next == current)
            return;

        // Modifier — неизменяемая запись: «поменять значение» = снять старую и повесить новую, одной правкой.
        block.Batch(() =>
        {
            if (old != null)
                block.RemoveModifier(old);
            if (next != 0f)
            {
                var modifier = new Modifier(id, ModifierKind.Flat, next, this);
                block.AddModifier(modifier);
                _primaryModifiers[id] = modifier;
            }
            else
            {
                _primaryModifiers.Remove(id);
            }
        });
        RefreshRow(id);
    }

    // ---------- Модели ----------

    private void BindModels()
    {
        BindStats(_stats);
        BindHero(_hero);
    }

    private bool HasStats() => _boundStats != null && IsInstanceValid(_boundStats);

    private void BindStats(StatsComponent? stats)
    {
        UnbindStats();

        _boundStats = stats;
        // Подписка на сигнал компонента, а не на Block.Changed: Setup компонента заменяет блок,
        // и подписка на старый блок молча перестала бы работать.
        if (_boundStats != null)
            _boundStats.StatsChanged += OnStatsChanged;

        RefreshAll();
    }

    private void UnbindStats()
    {
        // Компонент мог быть удалён раньше панели (IsInstanceValid — проверка висячего указателя, которой в C++ нет).
        if (_boundStats != null && IsInstanceValid(_boundStats))
            _boundStats.StatsChanged -= OnStatsChanged;

        _boundStats = null;
    }

    // Единственное место подписки на удары: общий источник попаданий героя — Hero.DamageDealt.
    // Он пересылает HitLanded любого оружия героя (меч, снаряды) и переживает смену оружия:
    // панели при смене переподписываться не нужно.
    private void BindHero(Hero? hero)
    {
        UnbindHero();

        // Без источника ударов строки «Последний удар» нет вовсе: прочерк выглядел бы как «ещё не бил».
        // Без героя нет и выбора оружия.
        _lastHitLabel.Visible = hero != null;
        _lastHitSeparator.Visible = hero != null;
        _weaponsSeparator.Visible = hero != null;
        _weaponsHeader.Visible = hero != null;
        _weaponRows.Visible = hero != null;

        _boundHero = hero;
        if (_boundHero != null)
        {
            _boundHero.DamageDealt += OnDamageDealt;
            _boundHero.WeaponsChanged += RefreshWeapons;
        }
        RefreshWeapons();

        // Прежний удар к новому герою не относится; тот же герой (возврат в дерево, повторный Setup) строку сохраняет.
        if (hero != _lastHitSource)
        {
            _lastHitSource = hero;
            _lastHitLabel.Text = LastHitPrefix + NoValue;
        }
    }

    private void UnbindHero()
    {
        if (_boundHero != null && IsInstanceValid(_boundHero))
        {
            _boundHero.DamageDealt -= OnDamageDealt;
            _boundHero.WeaponsChanged -= RefreshWeapons;
        }

        _boundHero = null;
    }

    // Обновляется и при скрытой панели: дёшево, а при открытии строка уже верная.
    private void OnStatsChanged(int statId)
    {
        // Число не из StatId (строки для него нет) пропускаем.
        if (_valueLabels.ContainsKey((StatId)statId))
            RefreshRow((StatId)statId);
    }

    private void OnDamageDealt(HurtboxComponent target, float damage, bool isCritical)
    {
        _lastHitLabel.Text = LastHitPrefix + FormatNumber(damage) + (isCritical ? CriticalSuffix : "");
    }
}
