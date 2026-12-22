using Game.Abilities;
using Game.Core.Stats;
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
/// Строка справа показывает характеристики героя, запас жизней и неуязвимость.
/// События боя (RunCombatEvents) создаёт сама сцена вместо RunController и пересылает в них Hero.ShotFired.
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

    /// <summary>События боя сцены: для проверок из C#.</summary>
    public RunCombatEvents Events => _events;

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
        _abilities.Setup(_hero, _events, _seed != 0 ? new System.Random(_seed) : new System.Random());

        _hud.Setup(_hero.Health);
        _hud.SetupShield(_hero.Shield);
        _hud.SetupWeapons(_hero);
        _hud.SetupMana(_hero.Mana);
        _hud.SetupAbilities(_abilities);

        // Кнопка — дочерний узел сцены: отписка не нужна.
        if (_lethalButton != null)
            _lethalButton.Pressed += () => DealLethalDamage();
    }

    public override void _Process(double delta)
    {
        if (_statsLabel == null)
            return;
        StatBlock stats = _hero.Stats.Block;
        HealthComponent health = _hero.Health;
        _statsLabel.Text =
            $"HP {health.Current:0}/{health.MaxHealth:0}   неуязвимость {health.InvulnerableTimeLeft:0.0} с\n" +
            $"Жизни {_hero.ExtraLivesLeft} (сгорело {_hero.ExtraLivesUsed})\n" +
            $"Крит {stats.Get(StatId.CritChance):0.00}   Атака {stats.Get(StatId.AttackSpeed):0.00}   " +
            $"Бег {stats.Get(StatId.MoveSpeed):0.00}\n" +
            $"Броня {stats.Get(StatId.Armor):0}   Мана/с {stats.Get(StatId.ManaRegen):0.0}";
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
        }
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
