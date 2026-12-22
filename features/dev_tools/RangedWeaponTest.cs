using Game.Enemies;
using Game.Player;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена лука: герой с RangedWeapon (bow.tres) вместо меча, мишени, стена, скелеты, отладочная панель.
/// ЛКМ — выстрел (удержание — серия), WASD — бег, R — новые скелеты в точках появления, F3 — панель характеристик.
/// Лежит в dev_tools/, потому что собирает героя и врагов вместе: weapons/ о них знать не может.
/// Открытые методы — для проверки без окна. В игру не входит.
/// </summary>
public partial class RangedWeaponTest : Node3D
{
    [Export] private Hero _hero = null!;

    /// <summary>Дерево анимаций героя: в нём клип атаки меняется на клип оружия (до слотов это делает сцена).</summary>
    [Export] private AnimationTree? _heroAnimationTree;

    /// <summary>Куда лук кладёт стрелы.</summary>
    [Export] private Node3D _projectiles = null!;

    [Export] private PackedScene _enemyScene = null!;
    [Export] private NavigationRegion3D _navigationRegion = null!;

    /// <summary>Узел, чьи дочерние Node3D — точки появления скелетов.</summary>
    [Export] private Node3D _spawnPoints = null!;

    /// <summary>Ставить скелетов в точки появления при запуске. Проверки без окна выключают и ставят сами.</summary>
    [Export] private bool _spawnOnReady = true;

    // Имя узла клипа атаки в дереве анимаций hero.tscn.
    private static readonly StringName AttackClipNode = "AttackClip";

    public override void _Ready()
    {
        // Запекание в главном потоке, как в EnemySandbox: сетка готова сразу, в том числе без окна.
        _navigationRegion.BakeNavigationMesh(onThread: false);

        _hero.Weapon.ProjectileParent = _projectiles;
        ApplyAttackClip();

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

    // Клип атаки героя — общий для всех экземпляров hero.tscn ресурс AnimationNodeAnimation. Правка меняет его
    // для всей запущенной игры, а не только для этой сцены; тестовой сцене, где герой один, это не мешает.
    // В игре клип по WeaponDef.AttackAnimation будет менять сам герой при смене оружия (слоты, шаг 5).
    private void ApplyAttackClip()
    {
        StringName? clipName = _hero.Weapon.Def?.AttackAnimation;
        if (clipName == null || clipName.IsEmpty)
            return;

        // is с объявлением переменной — как dynamic_cast с проверкой на nullptr в C++.
        if (_heroAnimationTree?.TreeRoot is AnimationNodeBlendTree tree
            && tree.GetNode(AttackClipNode) is AnimationNodeAnimation clip)
            clip.Animation = clipName;
        else
            GD.PushWarning($"{Name}: не найден узел {AttackClipNode} в дереве анимаций героя, клип атаки прежний.");
    }
}
