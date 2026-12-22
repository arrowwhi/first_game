using System.Collections.Generic;
using Game.Abilities;
using Game.Core.Stats;
using Game.Enemies;
using Game.Hud;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена способностей шага 8: герой (лук в слоте 1, меч в слоте 2), мишени, стена, HUD с маной, значками Q/E
/// и счётчиком жизней, контроллер способностей без захода. Клавиши: 1 — огненный шар, 2 — шанс крита, 3 — раздвоение
/// стрелы, 4 — скорость атаки, 5 — запас здоровья, 6 — скорость бега, 7 — броня, 8 — восстановление маны,
/// 9 — лечение за убийство, 0 — дополнительная жизнь; Q/E — применить, M — полная мана, X — сменить оружие, ЛКМ — выстрел,
/// J — 25 урона герою, K — смертельный урон (то же кнопкой), L — «убийство» (событие «при убийстве» без врага).
/// Кнопки слева — все способности набора (применяемые, пассивные, усиления) со счётом «N/M»: щелчок берёт;
/// F1 прячет и показывает их. N — мелкий скелет перед героем (проверка вихря, ледяной волны и замедления: над врагом
/// видна его скорость бега). Сетка навигации пекётся при запуске из пола и стены (группа ability_test_navigation).
/// Строка справа показывает характеристики героя, запас жизней и неуязвимость.
/// Способности оружия (пачка 2 шага 8): U — следующий вид врага для N (мелкий скелет, воин, усиленный воин, маг,
/// стрелок, босс), G — три скелета в ряд перед героем (пробивание, рикошет, цепная молния), H — скелет у стены
/// (отбрасывание), T — следующее оружие в слоте 1 (лук, посох, посох метеоров). Щит героя — ПКМ с мечом.
/// События боя (RunCombatEvents) создаёт сама сцена вместо RunController и, как он, пересылает в них Hero.ShotFired,
/// а сигналы оружия и щита — через HeroCombatRelay.
/// Лежит в dev_tools/, потому что собирает героя, способности и HUD вместе. Открытые методы — для проверки без окна.
/// В игру не входит.
/// </summary>
public partial class AbilityTest : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private RunAbilitiesController _abilities = null!;
    [Export] private HudRoot _hud = null!;

    /// <summary>Куда герой и способности кладут снаряды и взрывы.</summary>
    [Export] private Node3D _projectiles = null!;

    /// <summary>Оружие в слотах героя в этой сцене.</summary>
    [Export] private WeaponDef? _weapon1;
    [Export] private WeaponDef? _weapon2;

    /// <summary>Зерно генератора предложений; 0 — случайное.</summary>
    [Export] private int _seed = 1;

    /// <summary>Строка с характеристиками героя.</summary>
    [Export] private Label? _statsLabel;

    /// <summary>Кнопка «смертельный урон».</summary>
    [Export] private Button? _lethalButton;

    /// <summary>Куда положить кнопки взятия способностей (по одной на способность набора).</summary>
    [Export] private Container? _abilityButtons;

    /// <summary>Сетка навигации для врагов: пекётся в _Ready.</summary>
    [Export] private NavigationRegion3D? _navigationRegion;

    /// <summary>Враг по клавише N.</summary>
    [Export] private PackedScene? _enemyScene;

    /// <summary>На каком расстоянии перед героем встаёт враг по клавише N, м.</summary>
    [Export] private float _enemyDistance = 6f;

    /// <summary>Виды врагов по клавише U (для N): первый — тот же, что _enemyScene.</summary>
    [Export] private Godot.Collections.Array<PackedScene> _enemyKinds = new();

    /// <summary>Оружие слота 1 по клавише T (по кругу).</summary>
    [Export] private Godot.Collections.Array<WeaponDef> _weaponCycle = new();

    /// <summary>Точка у стены для скелета по клавише H (отбрасывание к стене).</summary>
    [Export] private Vector3 _wallEnemyPosition = new(-7.1f, 0f, 0f);

    /// <summary>Расстояние между скелетами ряда по клавише G, м.</summary>
    [Export] private float _groupSpacing = 1.6f;

    // Клавиши взятия способностей: Id по клавише. Dictionary — как std::unordered_map.
    private static readonly System.Collections.Generic.Dictionary<Key, string> AbilityKeys = new()
    {
        [Key.Key1] = "fireball",
        [Key.Key2] = "crit_chance",
        [Key.Key3] = "split_arrow",
        [Key.Key4] = "attack_speed",
        [Key.Key5] = "max_health",
        [Key.Key6] = "move_speed",
        [Key.Key7] = "armor",
        [Key.Key8] = "mana_regen",
        [Key.Key9] = "heal_on_kill",
        [Key.Key0] = "extra_life",
    };

    // События боя «захода» тестовой сцены: живут столько же, сколько сцена.
    private readonly RunCombatEvents _events = new();

    // Пересылка сигналов оружия и щита героя в _events (как у RunController).
    private readonly HeroCombatRelay _combatRelay = new();

    // Кнопки взятия по Id способности: подпись и доступность обновляются в _Process.
    private readonly Dictionary<string, Button> _buttons = new();

    // Враги, поставленные клавишей N, и подписи скорости над ними.
    private readonly List<(Enemy Enemy, Label3D Label)> _enemies = new();

    // Текущий вид врага для N (индекс в _enemyKinds) и текущее оружие слота 1 (индекс в _weaponCycle).
    private int _enemyKind;
    private int _weaponIndex;

    /// <summary>События боя сцены: для проверок из C#.</summary>
    public RunCombatEvents Events => _events;

    /// <summary>Сколько видов врагов можно поставить (клавиша U).</summary>
    public int EnemyKindCount => _enemyKinds.Count;

    // Пересылка подписана на героя и его оружие лямбдами, которые движок сам не снимет: отключаем при уходе из дерева.
    public override void _ExitTree()
    {
        _combatRelay.Disconnect();
    }

    // Вернулась в дерево — подключаем снова (первое подключение — в _Ready, после замены оружия героя).
    public override void _EnterTree()
    {
        if (IsNodeReady())
            _combatRelay.Connect(_hero, _events);
    }

    public override void _Ready()
    {
        // Дети готовы раньше родителя: герой уже создал стартовую пару из hero.tres, здесь она заменяется.
        _hero.ProjectileParent = _projectiles;
        _hero.SetWeaponInSlot(0, _weapon1);
        _hero.SetWeaponInSlot(1, _weapon2);
        if (_hero.ActiveSlot != 0)
            _hero.SwapWeapon();

        // Герой — дочерний узел сцены и живёт столько же: отписка не нужна.
        _hero.ShotFired += (weapon, projectile) => _events.RaiseShotFired(weapon, projectile);
        _combatRelay.Connect(_hero, _events);
        _abilities.Setup(_hero, _events, _seed != 0 ? new System.Random(_seed) : new System.Random());

        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        _hud.SetupWeapons(_hero);
        _hud.SetupMana(_hero.Mana);
        _hud.SetupAbilities(_abilities);

        // Кнопка — дочерний узел сцены: отписка не нужна.
        if (_lethalButton != null)
            _lethalButton.Pressed += () => DealLethalDamage();

        // Запекание в главном потоке, как в MageTest: сетка готова сразу, в том числе без окна.
        _navigationRegion?.BakeNavigationMesh(onThread: false);

        BuildAbilityButtons();
    }

    // По кнопке на каждую способность набора: щелчок — тот же TakeAbility, что у клавиш.
    private void BuildAbilityButtons()
    {
        if (_abilityButtons == null || _abilities.Pool == null)
            return;
        foreach (AbilityDef def in _abilities.Pool.Abilities)
        {
            if (def == null)
                continue;
            string id = def.Id;
            var button = new Button
            {
                // Без фокуса: Q, E и пробел остаются игре, а не кнопке.
                FocusMode = Control.FocusModeEnum.None,
                Alignment = HorizontalAlignment.Left,
                ClipText = true,
                CustomMinimumSize = new Vector2(180f, 0f),
            };
            button.AddThemeFontSizeOverride("font_size", 11);
            // Кнопка — дочерний узел сцены и живёт столько же: отписка не нужна.
            button.Pressed += () => TakeAbility(id);
            _abilityButtons.AddChild(button);
            _buttons[id] = button;
        }
    }

    public override void _Process(double delta)
    {
        RefreshAbilityButtons();
        RefreshEnemyLabels();
        if (_statsLabel == null)
            return;
        StatBlock stats = _hero.Stats.Block;
        HealthComponent health = _hero.Health;
        _statsLabel.Text =
            $"HP {health.Current:0}/{health.MaxHealth:0}   неуязвимость {health.InvulnerableTimeLeft:0.0} с\n" +
            $"Жизни {_hero.ExtraLivesLeft} (сгорело {_hero.ExtraLivesUsed})\n" +
            $"Крит {stats.Get(StatId.CritChance):0.00}   Атака {stats.Get(StatId.AttackSpeed):0.00}   " +
            $"Бег {stats.Get(StatId.MoveSpeed):0.00}\n" +
            $"Броня {stats.Get(StatId.Armor):0}   Мана/с {stats.Get(StatId.ManaRegen):0.0}\n" +
            $"N: {EnemyKindName(_enemyKind)}   в руках: {_hero.Weapon?.Def?.DisplayName ?? "—"}";
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Отладочные клавиши тестовой сцены, не действия ввода игры.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        if (AbilityKeys.TryGetValue(key.Keycode, out string? id))
        {
            TakeAbility(id);
            return;
        }

        switch (key.Keycode)
        {
            case Key.M:
                _hero.Mana.Refill();
                break;
            case Key.J:
                _hero.Health.TakeDamage(25f);
                break;
            case Key.K:
                DealLethalDamage();
                break;
            case Key.L:
                SimulateKill();
                break;
            case Key.N:
                SpawnEnemyOfKind(_enemyKind, _hero.GlobalPosition - _hero.GlobalBasis.Z * _enemyDistance);
                break;
            case Key.U:
                _enemyKind = _enemyKinds.Count > 0 ? (_enemyKind + 1) % _enemyKinds.Count : 0;
                break;
            case Key.G:
                SpawnGroup();
                break;
            case Key.H:
                SpawnEnemy(_wallEnemyPosition);
                break;
            case Key.T:
                CycleWeapon();
                break;
            case Key.F1:
                if (_abilityButtons != null)
                    _abilityButtons.Visible = !_abilityButtons.Visible;
                break;
        }
    }

    private void RefreshAbilityButtons()
    {
        foreach ((string id, Button button) in _buttons)
        {
            AbilityDef? def = _abilities.GetDef(id);
            if (def == null)
                continue;
            string kind = def.Kind switch
            {
                Game.Core.Abilities.AbilityKind.Active => "[Q/E] ",
                Game.Core.Abilities.AbilityKind.Upgrade => "+ ",
                _ => "",
            };
            // Счётчик впереди: длинное название обрезается справа, а «взято» остаётся видно.
            button.Text = $"{_abilities.TimesTaken(id)}/{def.MaxTakes} {kind}{def.DisplayName}";
            button.Disabled = !_abilities.CanTake(id);
        }
    }

    // Над каждым врагом — его скорость бега из характеристик: видно, как падает и возвращается замедление.
    private void RefreshEnemyLabels()
    {
        for (int i = _enemies.Count - 1; i >= 0; i--)
        {
            (Enemy enemy, Label3D label) = _enemies[i];
            if (!IsInstanceValid(enemy) || !IsInstanceValid(label))
            {
                _enemies.RemoveAt(i);
                continue;
            }
            label.Text = $"бег {enemy.MoveSpeed:0.0}";
        }
    }

    /// <summary>
    /// Мелкий скелет (или враг из _enemyScene) в этой точке с целью «герой». Возвращает его; null — сцена врага не задана.
    /// </summary>
    public Enemy? SpawnEnemy(Vector3 position) => SpawnEnemyScene(_enemyScene, position);

    /// <summary>Враг вида kind (индекс в списке клавиши U) в этой точке; null — нет такого вида.</summary>
    public Enemy? SpawnEnemyOfKind(int kind, Vector3 position)
    {
        if (kind < 0 || kind >= _enemyKinds.Count)
            return kind == 0 ? SpawnEnemy(position) : null;
        return SpawnEnemyScene(_enemyKinds[kind], position);
    }

    /// <summary>Три мелких скелета в ряд перед героем: на _enemyDistance и дальше через _groupSpacing.</summary>
    public Godot.Collections.Array<Enemy> SpawnGroup()
    {
        var group = new Godot.Collections.Array<Enemy>();
        Vector3 forward = -_hero.GlobalBasis.Z;
        for (int i = 0; i < 3; i++)
        {
            if (SpawnEnemy(_hero.GlobalPosition + forward * (_enemyDistance + _groupSpacing * i)) is Enemy enemy)
                group.Add(enemy);
        }
        return group;
    }

    /// <summary>Следующее оружие из _weaponCycle в слот 1 (он в руках после смены). Возвращает его Id.</summary>
    public string CycleWeapon()
    {
        if (_weaponCycle.Count == 0)
            return "";
        _weaponIndex = (_weaponIndex + 1) % _weaponCycle.Count;
        WeaponDef def = _weaponCycle[_weaponIndex];
        _hero.SetWeaponInSlot(0, def);
        if (_hero.ActiveSlot != 0)
            _hero.SwapWeapon();
        return def.Id;
    }

    private string EnemyKindName(int kind)
    {
        PackedScene? scene = kind >= 0 && kind < _enemyKinds.Count ? _enemyKinds[kind] : _enemyScene;
        return scene?.ResourcePath.GetFile().GetBaseName() ?? "—";
    }

    private Enemy? SpawnEnemyScene(PackedScene? scene, Vector3 position)
    {
        if (scene == null)
        {
            GD.PushError($"{Name}: не задана сцена врага (_enemyScene).");
            return null;
        }
        // Instantiate<T> создаёт копию сцены и приводит корень к типу, как static_cast после new в C++.
        var enemy = scene.Instantiate<Enemy>();
        enemy.Position = position;
        enemy.Setup(_hero);
        AddChild(enemy, forceReadableName: true);

        // Подпись — дочерний узел врага: уходит вместе с ним.
        var label = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 48,
            OutlineSize = 12,
            Position = new Vector3(0f, 2.9f, 0f),
            Modulate = new Color(0.6f, 0.85f, 1f),
        };
        enemy.AddChild(label);
        _enemies.Add((enemy, label));
        return enemy;
    }

    /// <summary>Берёт способность в обход экрана выбора: тот же RunAbilitiesController.Take.</summary>
    public bool TakeAbility(string id) => _abilities.Take(id);

    /// <summary>
    /// Смертельный урон герою: текущее здоровье + 1 через HealthComponent.TakeDamage (тот же путь, что удар врага
    /// после зоны). Возвращает, жив ли герой после удара.
    /// </summary>
    public bool DealLethalDamage()
    {
        _hero.Health.TakeDamage(_hero.Health.Current + 1f);
        return !_hero.IsDead;
    }

    /// <summary>«Убийство» без врага: событие «при убийстве» в точке героя. Для лечения за убийство.</summary>
    public void SimulateKill() => _events.RaiseEnemyKilled("test", _hero.GlobalPosition);
}
