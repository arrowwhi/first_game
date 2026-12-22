using Game.Enemies;
using Game.Player;
using Game.Weapons;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена лука: герой с луком (bow.tres) в слоте 1 и мечом в слоте 2, мишени, стена, скелеты, отладочная панель.
/// ЛКМ — выстрел (удержание — серия), WASD — бег, X — сменить оружие, R — новые скелеты в точках появления,
/// F3 — панель характеристик. Модель в руке и клип атаки по оружию ставит сам герой.
/// Лежит в dev_tools/, потому что собирает героя и врагов вместе: weapons/ о них знать не может.
/// Открытые методы — для проверки без окна. В игру не входит.
/// </summary>
public partial class RangedWeaponTest : Node3D
{
    [Export] private Hero _hero = null!;

    /// <summary>Оружие в слотах героя в этой сцене: лук в руках, второй слот — запасной.</summary>
    [Export] private WeaponDef? _weapon1;
    [Export] private WeaponDef? _weapon2;

    /// <summary>Куда лук кладёт стрелы.</summary>
    [Export] private Node3D _projectiles = null!;

    [Export] private PackedScene _enemyScene = null!;
    [Export] private NavigationRegion3D _navigationRegion = null!;

    /// <summary>Узел, чьи дочерние Node3D — точки появления скелетов.</summary>
    [Export] private Node3D _spawnPoints = null!;

    /// <summary>Ставить скелетов в точки появления при запуске. Проверки без окна выключают и ставят сами.</summary>
    [Export] private bool _spawnOnReady = true;

    public override void _Ready()
    {
        // Запекание в главном потоке, как в EnemySandbox: сетка готова сразу, в том числе без окна.
        _navigationRegion.BakeNavigationMesh(onThread: false);

        // Дети готовы раньше родителя: герой уже создал стартовую пару из hero.tres, здесь она заменяется.
        _hero.ProjectileParent = _projectiles;
        _hero.SetWeaponInSlot(0, _weapon1);
        _hero.SetWeaponInSlot(1, _weapon2);
        if (_hero.ActiveSlot != 0)
            _hero.SwapWeapon();

        if (_spawnOnReady)
            SpawnAtPoints();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Отладочная клавиша тестовой сцены, не действие ввода игры.
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.R })
            SpawnAtPoints();
    }

    /// <summary>Скелет в этой точке с целью «герой». Возвращает его.</summary>
    public Enemy SpawnSkeleton(Vector3 position)
    {
        // Instantiate<T> создаёт копию сцены и приводит корень к типу, как static_cast после new в C++.
        var enemy = _enemyScene.Instantiate<Enemy>();
        enemy.Position = position;
        enemy.Setup(_hero);
        AddChild(enemy, forceReadableName: true);
        return enemy;
    }

    /// <summary>По скелету в каждую точку появления.</summary>
    public void SpawnAtPoints()
    {
        foreach (Node child in _spawnPoints.GetChildren())
        {
            if (child is Node3D point)
                SpawnSkeleton(point.GlobalPosition);
        }
    }
}
