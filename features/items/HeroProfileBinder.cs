using Game.Core.Items;
using Game.Core.Progression;
using Game.Player;
using Game.Weapons;
using Godot;

namespace Game.Items;

/// <summary>
/// Связка героя в заходе с профилем (<see cref="HeroProfile"/>): характеристики, оружие в двух слотах и щит героя
/// берутся из профиля и пересчитываются на лету, когда профиль меняется (отладочная команда «надеть», раскладка очков).
/// Лежит в фиче предметов, потому что видит и героя, и базу предметов (<see cref="ItemDatabaseDef"/>): путь от предмета
/// Core к его WeaponDef и ShieldDef. Герой о связке не знает.
/// <list type="bullet">
/// <item>Характеристики: у героя свой блок; <see cref="HeroStatsMirror"/> копирует в него базы основных профиля
/// и повторяет модификаторы действующих предметов. Модификаторы захода (усиления, способности) остаются только у героя.</item>
/// <item>Оружие: предмет в месте Weapon1/Weapon2 → его база → WeaponDef → <see cref="Hero.SetWeaponInSlot"/>,
/// затем урон оружия = урон предмета (растёт с уровнем). Пустое место — пустой слот.</item>
/// <item>Щит: щит-предмет → ShieldDef его базы (<see cref="Shield.SetDef"/>); прочность — модификатор
/// ShieldDurability предмета. Нет щита-предмета — щита нет, ПКМ ничего не делает.</item>
/// <item>Правило щита: смена оружия в руках героя (<see cref="Hero.WeaponsChanged"/>) переключает активное место
/// в <see cref="Equipment.SetActiveWeapon"/>, а Core включает и выключает бонусы щита; зеркало их повторяет.</item>
/// </list>
/// Повторный <see cref="Setup"/> и выход из дерева снимают все подписки и модификаторы предметов с героя.
/// </summary>
public partial class HeroProfileBinder : Node
{
    private Hero? _hero;
    private HeroProfile? _profile;
    private ItemDatabaseDef? _database;

    // Пока не null — связка действует: подписки сделаны, модификаторы предметов висят на герое.
    private HeroStatsMirror? _mirror;
    private Hero? _boundHero;

    // Связка сама меняет оружие героя: его сигнал WeaponsChanged в это время не трогает активное место профиля.
    private bool _applying;

    /// <summary>
    /// Подключает героя к профилю. Звать после _Ready героя (Main зовёт из своего _Ready). Повторный вызов
    /// отвязывает прежние героя и профиль. Если узел ещё не в дереве, связка начнёт работать при входе в него.
    /// </summary>
    public void Setup(Hero hero, HeroProfile profile, ItemDatabaseDef database)
    {
        Unbind();
        _hero = hero;
        _profile = profile;
        _database = database;
        if (IsInsideTree())
            Bind();
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: подписки сняты в _ExitTree, восстанавливаем.
        if (_profile != null)
            Bind();
    }

    public override void _ExitTree()
    {
        // Профиль живёт в автозагрузке дольше сцены: подписки на него обязательно снимаем.
        Unbind();
    }

    private void Bind()
    {
        if (_mirror != null || _hero == null || _profile == null || _database == null || !IsInstanceValid(_hero))
            return;

        _boundHero = _hero;
        _mirror = new HeroStatsMirror(_profile, _hero.Stats.Block);
        _profile.Equipment.SlotChanged += OnSlotChanged;
        _hero.WeaponsChanged += OnHeroWeaponsChanged;

        _applying = true;
        ApplyWeapon(EquipSlot.Weapon1);
        ApplyWeapon(EquipSlot.Weapon2);
        // В руках — то же место, что активно в профиле (если там есть оружие; иначе герой сам берёт второе).
        int wanted = _profile.Equipment.ActiveWeapon == EquipSlot.Weapon2 ? 1 : 0;
        if (_hero.ActiveSlot != wanted && _hero.GetWeapon(wanted) != null)
            _hero.SwapWeapon();
        _applying = false;

        SyncActiveWeapon();
        ApplyShield();
    }

    private void Unbind()
    {
        if (_mirror == null)
            return;

        _mirror.Dispose();
        _mirror.Profile.Equipment.SlotChanged -= OnSlotChanged;
        if (_boundHero != null && IsInstanceValid(_boundHero))
            _boundHero.WeaponsChanged -= OnHeroWeaponsChanged;
        _mirror = null;
        _boundHero = null;
    }

    private void OnSlotChanged(EquipSlot slot, ItemInstance? item)
    {
        if (slot.IsWeapon())
        {
            _applying = true;
            ApplyWeapon(slot);
            _applying = false;
            SyncActiveWeapon();
        }
        else if (slot == EquipSlot.Shield)
        {
            ApplyShield();
        }
    }

    // Оружие места профиля → слот героя. Урон — после SetWeaponInSlot: Setup оружия пишет урон из WeaponDef,
    // а _Ready оружия Setup второй раз не зовёт, поэтому присвоенный урон предмета остаётся.
    private void ApplyWeapon(EquipSlot slot)
    {
        int index = slot == EquipSlot.Weapon1 ? 0 : 1;
        ItemInstance? item = _profile!.Equipment.Get(slot);
        WeaponDef? def = null;
        if (item != null)
        {
            def = _database!.TryGetBaseDef(item.Base.Id, out ItemBaseDef? baseDef) ? baseDef.Weapon : null;
            if (def == null)
                GD.PushError($"{Name}: у базы «{item.Base.Id}» нет WeaponDef в {_database.ResourcePath}, слот {index + 1} пуст.");
        }

        _boundHero!.SetWeaponInSlot(index, def);
        if (item != null && _boundHero.GetWeapon(index) is Weapon weapon)
            weapon.Damage = item.Damage;
    }

    // Щит-предмет → ShieldDef его базы; нет щита-предмета — щита нет.
    private void ApplyShield()
    {
        ShieldDef? def = null;
        if (_profile!.Equipment.Get(EquipSlot.Shield) is { } item)
        {
            def = _database!.TryGetBaseDef(item.Base.Id, out ItemBaseDef? baseDef) ? baseDef.Shield : null;
            if (def == null)
                GD.PushError($"{Name}: у базы «{item.Base.Id}» нет ShieldDef в {_database.ResourcePath}, щита нет.");
        }

        _boundHero!.Shield.SetDef(def);
    }

    // Оружие в руках героя сменилось (X, отладочная панель): активное место профиля — то же. Бонусы щита
    // включит или выключит Equipment, зеркало повторит их на герое.
    private void OnHeroWeaponsChanged()
    {
        if (!_applying)
            SyncActiveWeapon();
    }

    private void SyncActiveWeapon()
    {
        if (_profile == null || _boundHero == null || !IsInstanceValid(_boundHero))
            return;
        _profile.Equipment.SetActiveWeapon(_boundHero.ActiveSlot == 0 ? EquipSlot.Weapon1 : EquipSlot.Weapon2);
    }
}
