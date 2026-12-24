using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Camp;

/// <summary>
/// Экран экипировки и рюкзака в лагере (PLAN.md, шаг 10; DESIGN.md, 6.3). Презентер по правилам интерфейса
/// (CLAUDE.md, «Интерфейс»): модель — <see cref="HeroProfile"/> (экипировка, рюкзак, характеристики, кошелёк),
/// вид — ячейки <see cref="ItemCell"/>, подсказка, строки характеристик. Ячейки только сообщают о действиях игрока,
/// экран переводит их в вызовы Core (<see cref="ItemTransfer"/>, <see cref="Equipment.TrySwap"/>,
/// <see cref="Backpack.Swap"/>, <see cref="Backpack.Move"/>) и перерисовывается по событиям модели.
/// <para>
/// Модель экран не создаёт и не сохраняет: профиль и названия приходят через <see cref="Setup"/>, а о том,
/// что игрок что-то поменял, экран сообщает наружу сигналами <see cref="EquipmentChangedEventHandler"/> и
/// <see cref="BackpackChangedEventHandler"/> — по одному на действие. Пересчёт героя и сохранение — дело того,
/// кто ставит экран (<see cref="CampScreen"/>).
/// </para>
/// <para>
/// Шаг 13 (DESIGN.md, 6.6): чужое оружие и щит не надеваются — причину (<see cref="EquipRefusal"/>) экран пишет
/// в строке состояния с названием класса. У класса без слота щита ячейка щита выключена. Рюкзак после загрузки
/// старого сохранения может быть переполнен: ячеек тогда столько, сколько предметов, класть новые нельзя.
/// По <see cref="HeroProfile.ClassChanged"/> экран перерисовывается целиком.
/// </para>
/// Адрес ячейки — <see cref="Vector2I"/>: X — контейнер (<see cref="EquipmentContainer"/> или
/// <see cref="BackpackContainer"/>), Y — число <see cref="EquipSlot"/> или номер ячейки рюкзака.
/// </summary>
public partial class InventoryScreen : Control
{
    public const int EquipmentContainer = 0;
    public const int BackpackContainer = 1;

    /// <summary>Игрок поменял экипировку (надел, снял, переложил оружие). Один раз на действие.</summary>
    [Signal] public delegate void EquipmentChangedEventHandler();

    /// <summary>Игрок поменял содержимое или порядок рюкзака. Один раз на действие.</summary>
    [Signal] public delegate void BackpackChangedEventHandler();

    // Какие характеристики показывает панель: то, что меняют предметы из data/items/, и основные. Строку, которая
    // не нужна классу героя (прочность щита у класса без слота щита, ClassStatRelevance), панель прячет.
    private static readonly StatId[] ShownStats =
    [
        StatId.Strength, StatId.Agility, StatId.Intelligence, StatId.Endurance, StatId.MaxHealth, StatId.MaxMana,
        StatId.Armor, StatId.MoveSpeed, StatId.AttackSpeed, StatId.CritChance, StatId.MeleePower,
        StatId.RangedPower, StatId.MagicPower, StatId.ShieldDurability,
    ];

    [Export] private PackedScene _cellScene = null!;
    [Export] private PackedScene _statRowScene = null!;

    [ExportGroup("Узлы")]
    [Export] private ItemCell _weapon1Cell = null!;
    [Export] private ItemCell _weapon2Cell = null!;
    [Export] private ItemCell _shieldCell = null!;
    [Export] private ItemCell _helmetCell = null!;
    [Export] private ItemCell _chestCell = null!;
    [Export] private ItemCell _bootsCell = null!;
    [Export] private ItemCell _amuletCell = null!;
    [Export] private Control _weapon1Mark = null!;
    [Export] private Control _weapon2Mark = null!;
    [Export] private GridContainer _backpackGrid = null!;
    [Export] private Label _backpackCount = null!;
    [Export] private Container _statsBox = null!;
    [Export] private GoldLabel _gold = null!;
    [Export] private Label _status = null!;
    [Export] private ItemTooltip _tooltip = null!;

    // Тексты строки состояния. Значения записаны в inventory_screen.tscn; {0}, {1} — подстановки string.Format.
    [ExportGroup("Тексты")]
    /// <summary>Описание предмета: {0} — название, {1} — редкость, {2} — уровень.</summary>
    [Export] private string _itemFormat = "";
    [Export] private string _equippedFormat = "";
    [Export] private string _replacedFormat = "";
    [Export] private string _unequippedFormat = "";
    [Export] private string _weaponMovedFormat = "";
    [Export] private string _weaponsSwappedText = "";
    [Export] private string _backpackSwappedText = "";
    [Export] private string _backpackMovedFormat = "";
    [Export] private string _alreadyLastFormat = "";
    [Export] private string _wrongSlotFormat = "";
    /// <summary>Чужой класс (DESIGN.md, 6.6): {0} — описание предмета, {1} — название класса предмета.</summary>
    [Export] private string _wrongClassFormat = "";
    /// <summary>У класса героя нет слота щита: {0} — название класса героя.</summary>
    [Export] private string _noShieldSlotFormat = "";
    [Export] private string _backpackFullText = "";
    [Export] private string _refusedText = "";

    private readonly Dictionary<EquipSlot, ItemCell> _equipmentCells = new();
    private readonly List<ItemCell> _backpackCells = new();
    private readonly HashSet<ItemCell> _ownCells = new();
    private readonly Dictionary<StatId, StatRow> _statRows = new();

    private HeroProfile? _profile;
    private IItemTextSource? _texts;

    // Профиль, на события которого экран подписан прямо сейчас. Отдельно от _profile: вне дерева подписок нет,
    // а _profile помнит, к чему привязаться при возвращении (как у HudRoot).
    private HeroProfile? _bound;

    private string _backpackCountFormat = "";

    // Vector2I? — адрес, которого может не быть, как std::optional<Vector2I>.
    private Vector2I? _hovered;

    // Откуда тащат предмет: адрес ячейки этого экрана, пока идёт перетаскивание.
    private Vector2I? _dragFrom;

    // Действие игрока идёт прямо сейчас: события модели только отмечаются, перерисовка и сигналы наружу — после.
    private bool _inAction;
    private bool _equipmentDirty;
    private bool _backpackDirty;

    /// <summary>Текст строки состояния: итог последнего действия или причина отказа. Для проверок скриптом.</summary>
    public string StatusText => _status.Text;

    /// <summary>Какое место для оружия отмечено как активное: число <see cref="EquipSlot"/>, 0 — никакое.</summary>
    public int MarkedActiveWeapon =>
        _weapon1Mark.Modulate.A > 0f ? (int)EquipSlot.Weapon1 : _weapon2Mark.Modulate.A > 0f ? (int)EquipSlot.Weapon2 : 0;

    /// <summary>Текст строки «Занято» рюкзака. Для проверок скриптом.</summary>
    public string BackpackCountText => _backpackCount.Text;

    /// <summary>
    /// Подключает модель: профиль героя и поставщика названий предметов. Можно вызывать до добавления в дерево
    /// и после, в том числе повторно с другим профилем (новая игра, загрузка): от прежнего экран отпишется.
    /// </summary>
    /// <param name="profile">Профиль героя. Экран меняет его экипировку и рюкзак только через Core.</param>
    /// <param name="texts">Названия баз и бонусов и значки предметов; <c>null</c> — вместо названий Id, вместо значков буквы.</param>
    public void Setup(HeroProfile profile, IItemTextSource? texts)
    {
        ArgumentNullException.ThrowIfNull(profile);
        Unbind();
        _profile = profile;
        _texts = texts;

        // До _Ready узлы ещё не назначены: только запоминаем, привяжет _Ready.
        if (IsNodeReady())
        {
            _tooltip.Setup(texts);
            if (IsInsideTree())
                Bind();
        }
    }

    /// <summary>Ячейка по адресу; <c>null</c> — такой нет.</summary>
    public ItemCell? CellAt(Vector2I address) => address.X switch
    {
        EquipmentContainer => _equipmentCells.GetValueOrDefault((EquipSlot)address.Y),
        BackpackContainer => address.Y >= 0 && address.Y < _backpackCells.Count ? _backpackCells[address.Y] : null,
        _ => null,
    };

    /// <summary>
    /// Строка характеристики на панели; <c>null</c> — эта характеристика на панели не бывает. Строка, не нужная
    /// классу героя, есть, но скрыта (<c>Visible = false</c>).
    /// </summary>
    public StatRow? StatRowFor(StatId stat) => _statRows.GetValueOrDefault(stat);

    /// <summary>
    /// Показывает подсказку предмета по адресу рядом с его ячейкой. У предмета рюкзака — сравнение с надетым
    /// (<see cref="ComparisonSlot"/>), у надетого сравнения нет. Пустая ячейка подсказку прячет. Так же работает наведение.
    /// </summary>
    public void ShowTooltipFor(Vector2I address)
    {
        if (ModelItem(address) is not { } item || CellAt(address) is not { } cell || _profile is null)
        {
            _tooltip.Hide();
            return;
        }

        ItemComparison? comparison = address.X == BackpackContainer && ComparisonSlot(item) is { } slot
            ? ItemComparison.Compare(item, _profile.Equipment.Get(slot))
            : null;
        _tooltip.ShowFor(item, comparison);
        _tooltip.PlaceNear(cell.GetGlobalRect());
    }

    /// <summary>
    /// С каким местом сравнивать предмет рюкзака. Не оружие — со своим местом. Оружие — с активным местом
    /// (что сейчас в руках), а если руки пусты — со вторым местом для оружия, когда там что-то есть.
    /// До <see cref="Setup"/> профиля нет — <c>null</c>.
    /// </summary>
    public EquipSlot? ComparisonSlot(ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (_profile is null)
            return null;

        Equipment equipment = _profile.Equipment;
        if (item.Slot != ItemSlot.Weapon)
            return equipment.PreferredSlot(item);

        EquipSlot other = equipment.ActiveWeapon == EquipSlot.Weapon1 ? EquipSlot.Weapon2 : EquipSlot.Weapon1;
        return equipment.ActiveWeaponItem is null && equipment.Get(other) is not null ? other : equipment.ActiveWeapon;
    }

    public override void _Ready()
    {
        _equipmentCells[EquipSlot.Weapon1] = _weapon1Cell;
        _equipmentCells[EquipSlot.Weapon2] = _weapon2Cell;
        _equipmentCells[EquipSlot.Shield] = _shieldCell;
        _equipmentCells[EquipSlot.Helmet] = _helmetCell;
        _equipmentCells[EquipSlot.Chest] = _chestCell;
        _equipmentCells[EquipSlot.Boots] = _bootsCell;
        _equipmentCells[EquipSlot.Amulet] = _amuletCell;
        foreach ((EquipSlot slot, ItemCell cell) in _equipmentCells)
        {
            cell.EmptyHint = ItemTextFormat.EquipSlotName(slot);
            Prepare(cell, new Vector2I(EquipmentContainer, (int)slot));
        }

        foreach (StatId stat in ShownStats)
        {
            var row = _statRowScene.Instantiate<StatRow>();
            _statsBox.AddChild(row);
            _statRows[stat] = row;
        }

        // Формат берётся из текста надписи в сцене, как у HudRoot: текст живёт в .tscn, код только подставляет числа.
        _backpackCountFormat = _backpackCount.Text;
        _tooltip.Setup(_texts);

        if (_profile is not null)
            Bind();
        else
            RefreshAll();
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: _Ready второй раз не придёт, а подписки сняты в _ExitTree.
        if (IsNodeReady() && _profile is not null)
            Bind();
    }

    public override void _ExitTree()
    {
        // Профиль живёт дольше экрана (его держит лагерь или Session): без отписки события Core звали бы удалённый узел.
        Unbind();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationDragBegin)
            OnDragBegin();
        else if (what == NotificationDragEnd)
            OnDragEnd();
    }

    private void Prepare(ItemCell cell, Vector2I address)
    {
        cell.Address = address;
        // Правило экрана, а не ячейки: принимается только перенос, который Core выполнит (см. Refusal).
        cell.DropFilter = drag => IsOwn(drag) && Refusal(drag.From.AsVector2I(), address) is null;
        // Ячейки — дети экрана и живут не дольше его: от их сигналов не отписываемся.
        cell.DoubleClicked += OnCellDoubleClicked;
        cell.Dropped += OnCellDropped;
        cell.HoverStarted += OnCellHoverStarted;
        cell.HoverEnded += OnCellHoverEnded;
        _ownCells.Add(cell);
    }

    // Ячеек рюкзака столько, сколько его вместимость, а если предметов больше (рюкзак переполнен после загрузки
    // старого сохранения) — сколько предметов: все предметы видны. Число может смениться с новым профилем.
    private void EnsureBackpackCells(int capacity)
    {
        while (_backpackCells.Count > capacity)
        {
            ItemCell last = _backpackCells[^1];
            _backpackCells.RemoveAt(_backpackCells.Count - 1);
            _ownCells.Remove(last);
            last.QueueFree();
        }

        while (_backpackCells.Count < capacity)
        {
            var cell = _cellScene.Instantiate<ItemCell>();
            _backpackGrid.AddChild(cell);
            Prepare(cell, new Vector2I(BackpackContainer, _backpackCells.Count));
            _backpackCells.Add(cell);
        }
    }

    private void Bind()
    {
        if (_profile is null || ReferenceEquals(_bound, _profile))
            return;
        Unbind();

        _bound = _profile;
        // += на event — добавить обработчик в список, -= в Unbind убирает тот же метод (сравнение по объекту и методу).
        _bound.Backpack.Changed += OnBackpackChanged;
        _bound.Equipment.SlotChanged += OnSlotChanged;
        _bound.Equipment.ActiveWeaponChanged += OnActiveWeaponChanged;
        _bound.Stats.Changed += OnStatChanged;
        _bound.Wallet.Changed += OnWalletChanged;
        _bound.ClassChanged += OnClassChanged;

        RefreshAll();
    }

    private void Unbind()
    {
        if (_bound is null)
            return;

        _bound.Backpack.Changed -= OnBackpackChanged;
        _bound.Equipment.SlotChanged -= OnSlotChanged;
        _bound.Equipment.ActiveWeaponChanged -= OnActiveWeaponChanged;
        _bound.Stats.Changed -= OnStatChanged;
        _bound.Wallet.Changed -= OnWalletChanged;
        _bound.ClassChanged -= OnClassChanged;
        _bound = null;
    }

    // --- События модели ---

    private void OnBackpackChanged()
    {
        _backpackDirty = true;
        if (!_inAction)
            RefreshAll();
    }

    private void OnSlotChanged(EquipSlot slot, ItemInstance? item)
    {
        _equipmentDirty = true;
        if (!_inAction)
            RefreshAll();
    }

    private void OnActiveWeaponChanged(EquipSlot slot)
    {
        _equipmentDirty = true;
        if (!_inAction)
            RefreshAll();
    }

    private void OnStatChanged(StatId stat) => RefreshStat(stat);

    private void OnWalletChanged(int amount) => _gold.Amount = amount;

    // Смена класса меняет, что можно надеть, и слот щита: перерисовать всё. Само действие пришло извне (лагерь),
    // поэтому сигналов наружу нет: сохраняет тот, кто сменил класс.
    private void OnClassChanged(HeroClass heroClass)
    {
        if (!_inAction)
            RefreshAll();
    }

    // --- Действия игрока ---

    private void OnCellDropped(Variant from, Variant to)
    {
        _tooltip.Hide();
        Vector2I source = from.AsVector2I();
        Vector2I target = to.AsVector2I();
        RunAction(() => Transfer(source, target));
    }

    private void OnCellDoubleClicked(Variant address)
    {
        Vector2I clicked = address.AsVector2I();
        RunAction(() => QuickMove(clicked));
    }

    // Одно действие игрока: вызовы Core, затем одна перерисовка и не больше одного сигнала каждого вида.
    // Изменения внутри одного переноса (например, обмен оружия даёт два SlotChanged) снаружи видны как одно.
    private void RunAction(Func<string?> action)
    {
        _equipmentDirty = false;
        _backpackDirty = false;
        _inAction = true;
        string? status;
        try
        {
            status = action();
        }
        finally
        {
            // finally выполняется и при исключении, как деструктор RAII-обёртки: флаг не залипнет.
            _inAction = false;
        }

        if (status is not null)
            _status.Text = status;

        bool equipment = _equipmentDirty;
        bool backpack = _backpackDirty;
        if (equipment || backpack)
            RefreshAll();
        if (equipment)
            EmitSignal(SignalName.EquipmentChanged);
        if (backpack)
            EmitSignal(SignalName.BackpackChanged);
    }

    /// <summary>
    /// Почему перенос из <paramref name="from"/> в <paramref name="to"/> не будет сделан; <c>null</c> — будет.
    /// Одно правило для фильтра ячеек (запрет виден заранее), строки состояния и самого переноса.
    /// </summary>
    private string? Refusal(Vector2I from, Vector2I to)
    {
        if (_profile is null || ModelItem(from) is not { } item)
            return _refusedText;

        switch (from.X, to.X)
        {
            // В место снаряжения — только подходящий тип. Из места в место так проходит только оружие.
            case (BackpackContainer, EquipmentContainer):
            case (EquipmentContainer, EquipmentContainer):
            {
                var slot = (EquipSlot)to.Y;
                if (!slot.Accepts(item.Slot))
                    return Format(_wrongSlotFormat, Describe(item), ItemTextFormat.EquipSlotName(slot));
                return ClassRefusalText(item);
            }

            // Из снаряжения в рюкзак: на подходящий предмет — обмен (место в рюкзаке не нужно), иначе — в конец.
            // Обмен — это «надеть предмет из рюкзака», поэтому предмет чужого класса так не надеть (шаг 13).
            case (EquipmentContainer, BackpackContainer):
            {
                var slot = (EquipSlot)from.Y;
                if (BackpackItem(to.Y) is { } target && slot.Accepts(target.Slot))
                    return ClassRefusalText(target);
                return _profile.Backpack.IsFull ? _backpackFullText : null;
            }

            case (BackpackContainer, BackpackContainer):
                return null;

            default:
                return _refusedText;
        }
    }

    // Перенос перетаскиванием. Возвращает текст для строки состояния.
    private string Transfer(Vector2I from, Vector2I to)
    {
        if (Refusal(from, to) is { } refusal)
            return refusal;

        HeroProfile profile = _profile!;
        ItemInstance item = ModelItem(from)!;
        switch (from.X, to.X)
        {
            case (BackpackContainer, EquipmentContainer):
                return EquipFromBackpack(from.Y, (EquipSlot)to.Y);

            case (EquipmentContainer, BackpackContainer):
            {
                var slot = (EquipSlot)from.Y;
                if (BackpackItem(to.Y) is { } target && slot.Accepts(target.Slot))
                {
                    // Обмен — то же, что надеть предмет из этой ячейки: прежний встанет на его место.
                    return ItemTransfer.EquipFromBackpack(profile.Equipment, profile.Backpack, to.Y, slot, out EquipRefusal reason)
                        ? Format(_replacedFormat, Describe(target), Describe(item))
                        : RefusalText(target, reason);
                }

                return Unequip(slot);
            }

            case (EquipmentContainer, EquipmentContainer):
            {
                var fromSlot = (EquipSlot)from.Y;
                var toSlot = (EquipSlot)to.Y;
                bool swapped = profile.Equipment.Get(toSlot) is not null;
                if (!profile.Equipment.TrySwap(fromSlot, toSlot))
                    return _refusedText;
                return swapped ? _weaponsSwappedText : Format(_weaponMovedFormat, Describe(item), ItemTextFormat.EquipSlotName(toSlot));
            }

            case (BackpackContainer, BackpackContainer):
            {
                Backpack backpack = profile.Backpack;
                // На предмет — поменять местами; на пустую ячейку — в конец (пустых ячеек между предметами не бывает).
                if (to.Y < backpack.Count)
                    return backpack.Swap(from.Y, to.Y) ? _backpackSwappedText : _refusedText;
                return backpack.Move(from.Y, backpack.Count - 1)
                    ? Format(_backpackMovedFormat, Describe(item))
                    : Format(_alreadyLastFormat, Describe(item));
            }

            default:
                return _refusedText;
        }
    }

    // Двойной щелчок: предмет рюкзака надевается (Equipment.PreferredSlot), надетый снимается в рюкзак.
    // По пустой ячейке — ничего, строка состояния не меняется.
    private string? QuickMove(Vector2I address)
    {
        if (_profile is null || ModelItem(address) is not { } item)
            return null;

        return address.X == BackpackContainer
            ? EquipFromBackpack(address.Y, _profile.Equipment.PreferredSlot(item))
            : Unequip((EquipSlot)address.Y);
    }

    private string EquipFromBackpack(int index, EquipSlot slot)
    {
        HeroProfile profile = _profile!;
        ItemInstance item = profile.Backpack.Items[index];
        if (!slot.Accepts(item.Slot))
            return Format(_wrongSlotFormat, Describe(item), ItemTextFormat.EquipSlotName(slot));

        ItemInstance? previous = profile.Equipment.Get(slot);
        if (!ItemTransfer.EquipFromBackpack(profile.Equipment, profile.Backpack, index, slot, out EquipRefusal reason))
            return RefusalText(item, reason);

        return previous is null
            ? Format(_equippedFormat, Describe(item), ItemTextFormat.EquipSlotName(slot))
            : Format(_replacedFormat, Describe(item), Describe(previous));
    }

    private string Unequip(EquipSlot slot)
    {
        HeroProfile profile = _profile!;
        if (profile.Equipment.Get(slot) is not { } item)
            return _refusedText;
        if (profile.Backpack.IsFull)
            return _backpackFullText;

        return ItemTransfer.UnequipToBackpack(profile.Equipment, profile.Backpack, slot)
            ? Format(_unequippedFormat, Describe(item))
            : _refusedText;
    }

    // Текст отказа по классу (чужой класс, нет слота щита); null — класс подходит.
    private string? ClassRefusalText(ItemInstance item)
    {
        Equipment equipment = _profile!.Equipment;
        EquipRefusal reason = Equipment.ClassRefusal(item, equipment.Class, equipment.HasShieldSlot);
        return reason == EquipRefusal.None ? null : RefusalText(item, reason);
    }

    // Текст строки состояния по причине отказа Core.
    private string RefusalText(ItemInstance item, EquipRefusal reason) => reason switch
    {
        EquipRefusal.WrongClass => Format(_wrongClassFormat, Describe(item), ItemTextFormat.ClassName(item.HeroClass, _texts)),
        EquipRefusal.NoShieldSlot => Format(_noShieldSlotFormat, ItemTextFormat.ClassName(_profile!.Class, _texts)),
        _ => _refusedText,
    };

    // --- Перетаскивание: причина отказа в строке состояния ---

    private bool IsOwn(ItemDragData drag) => drag.Source is { } source && _ownCells.Contains(source);

    private void OnDragBegin()
    {
        // Данные перетаскивания доступны всем узлам в момент начала; запоминаем, только если тащат из этого экрана.
        _dragFrom = GetViewport().GuiGetDragData().AsGodotObject() is ItemDragData drag && IsOwn(drag)
            ? drag.From.AsVector2I()
            : null;
        if (_dragFrom is not null)
            _tooltip.Hide(); // подсказка закрывала бы ячейки, на которые можно бросить предмет
    }

    // Перетаскивание кончилось без переноса над ячейкой, которая предмет не приняла: фильтр показал запрет курсором,
    // а здесь та же причина пишется словами. Модель не менялась, сигналов наружу нет.
    // Ячейка под курсором — по наведению (HoverStarted приходит и во время перетаскивания), а не по позиции мыши:
    // позиция мыши в окне читает системный курсор, и проверка скриптом её не задаёт.
    // После удачного переноса подсказка показывается заново здесь: Dropped приходит из _DropData, пока Godot ещё
    // считает, что перетаскивание идёт (dragging сбрасывается и DragEnd рассылается после _DropData), и RefreshAll
    // её прятал.
    private void OnDragEnd()
    {
        Vector2I? from = _dragFrom;
        _dragFrom = null;
        if (from is not { } source)
            return;

        if (GetViewport().GuiIsDragSuccessful())
        {
            if (_hovered is { } hovered)
                ShowTooltipFor(hovered);
            return;
        }

        if (_hovered is { } target && target != source && Refusal(source, target) is { } reason)
            _status.Text = reason;
    }

    private void OnCellHoverStarted(Variant address)
    {
        _hovered = address.AsVector2I();
        if (GetViewport().GuiIsDragging())
            _tooltip.Hide();
        else
            ShowTooltipFor(_hovered.Value);
    }

    private void OnCellHoverEnded(Variant address)
    {
        if (_hovered == address.AsVector2I())
            _hovered = null;
        _tooltip.Hide();
    }

    // --- Перерисовка ---

    // Значок предмета от поставщика: свой у именного, иначе значок базы. Без поставщика или значка ячейка покажет букву.
    private Texture2D? IconOf(ItemInstance? item) => item is null ? null : _texts?.Icon(item);

    private void RefreshAll()
    {
        HeroProfile? profile = _bound;
        foreach ((EquipSlot slot, ItemCell cell) in _equipmentCells)
        {
            ItemInstance? item = profile?.Equipment.Get(slot);
            cell.ShowItem(item, IconOf(item));
        }
        // Слот щита у класса без щита виден, но выключен: тень и курсор запрета, предметы в него не бросаются.
        _shieldCell.Disabled = profile is not null && !profile.Equipment.HasShieldSlot;
        _tooltip.HeroClass = profile?.Class ?? HeroClass.None;

        Backpack? backpack = profile?.Backpack;
        if (backpack is not null)
            EnsureBackpackCells(Math.Max(backpack.Capacity, backpack.Count));
        for (int i = 0; i < _backpackCells.Count; i++)
        {
            ItemInstance? item = backpack is not null && i < backpack.Count ? backpack.Items[i] : null;
            _backpackCells[i].ShowItem(item, IconOf(item));
        }
        _backpackCount.Text = Format(_backpackCountFormat, backpack?.Count ?? 0, backpack?.Capacity ?? 0);

        // Отметка «в руках» — прозрачностью, а не Visible: так раскладка не прыгает при смене активного места.
        EquipSlot? active = profile?.Equipment.ActiveWeapon;
        _weapon1Mark.Modulate = active == EquipSlot.Weapon1 ? Colors.White : Colors.Transparent;
        _weapon2Mark.Modulate = active == EquipSlot.Weapon2 ? Colors.White : Colors.Transparent;

        foreach (StatId stat in ShownStats)
            RefreshStat(stat);
        _gold.Amount = profile?.Wallet.Amount ?? 0;

        // Под курсором мог смениться предмет (перенесён, ячейки сдвинулись): подсказка не должна устаревать.
        if (_hovered is { } hovered && !GetViewport().GuiIsDragging())
            ShowTooltipFor(hovered);
        else
            _tooltip.Hide();
    }

    private void RefreshStat(StatId stat)
    {
        if (_statRows.TryGetValue(stat, out StatRow? row))
        {
            string value = _bound is null ? "" : ItemTextFormat.StatTotal(stat, _bound.Stats.Get(stat));
            row.Set(ItemTextFormat.StatName(stat), value);
            // Класс меняется только сменой класса, после неё RefreshAll проходит все строки.
            row.Visible = ClassStatRelevance.IsShown(stat, _bound?.ClassSpec);
        }
    }

    // --- Модель по адресу ---

    // Предмет по адресу — из модели, а не из ячейки: ячейка только показывает.
    private ItemInstance? ModelItem(Vector2I address) => address.X switch
    {
        EquipmentContainer when _profile is not null && Enum.IsDefined((EquipSlot)address.Y) =>
            _profile.Equipment.Get((EquipSlot)address.Y),
        BackpackContainer => BackpackItem(address.Y),
        _ => null,
    };

    private ItemInstance? BackpackItem(int index) =>
        _profile is not null && index >= 0 && index < _profile.Backpack.Count ? _profile.Backpack.Items[index] : null;

    private string Describe(ItemInstance item) =>
        Format(_itemFormat, ItemTextFormat.ItemName(item, _texts), ItemTextFormat.RarityName(item.Rarity), item.Level);

    // params object[] — переменное число аргументов, как variadic-функция C++; string.Format подставляет их в {0}, {1}.
    private static string Format(string format, params object[] args) =>
        string.Format(CultureInfo.InvariantCulture, format, args);
}
