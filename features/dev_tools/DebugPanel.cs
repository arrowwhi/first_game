using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Stats;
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

    public override void _Ready()
    {
        // % — поиск по уникальному имени внутри этой сцены.
        _panel = GetNode<Control>("%Panel");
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

    // ---------- Основные ----------

    private void ChangePrimary(StatId id, float delta)
    {
        if (!HasStats())
            return;

        float current = _boundStats!.Block.GetBase(id);
        float next = Mathf.Max(current + delta, 0f);
        if (next == current)
            return;

        // Зависящие производные обновит сигнал StatsChanged. Строку самой основной перечитываем явно:
        // если модификатор держит итог на месте (×0), сигнала не будет, а база изменилась.
        _boundStats.SetPrimaryBase((int)id, next);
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
