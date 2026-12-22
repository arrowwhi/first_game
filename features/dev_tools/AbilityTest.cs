using Game.Abilities;
using Game.Hud;
using Game.Player;
using Game.Weapons;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена способностей шага 8: герой (лук в слоте 1, меч в слоте 2), мишени, стена, HUD с маной и значками Q/E
/// и контроллер способностей без захода. Клавиши: 1 — взять огненный шар, 2 — взять шанс крита, 3 — взять раздвоение
/// стрелы, Q/E — применить, M — полная мана, X — сменить оружие, ЛКМ — выстрел.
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
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Отладочные клавиши тестовой сцены, не действия ввода игры.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.Key1:
                TakeAbility("fireball");
                break;
            case Key.Key2:
                TakeAbility("crit_chance");
                break;
            case Key.Key3:
                TakeAbility("split_arrow");
                break;
            case Key.M:
                _hero.Mana.Refill();
                break;
        }
    }

    /// <summary>Берёт способность в обход экрана выбора: тот же RunAbilitiesController.Take.</summary>
    public bool TakeAbility(string id) => _abilities.Take(id);
}
