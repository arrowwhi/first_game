using Godot;

namespace Game.Arenas;

/// <summary>
/// Корень сцены арены: отдаёт сборщику захода точку старта героя и узел точек появления врагов.
/// Сама арена ничего не делает: геометрия, свет и навигационная сетка — узлы её сцены.
/// Сцену арены уровня назначает <c>LevelDef.Arena</c>, ставит под узел <c>Stage</c> корень захода <c>Main</c>.
/// </summary>
/// <remarks>
/// Ссылки — через [Export], а не поиск по имени узла: сборщик не знает, как устроена сцена арены внутри.
/// Свойства имеют типы Godot (<see cref="Node3D"/>), поэтому их видят и сценарии GDScript.
/// </remarks>
public partial class Arena : Node3D
{
    /// <summary>Точка, где встаёт герой в начале захода.</summary>
    [Export] private Node3D _heroStart = null!;

    /// <summary>Узел, чьи дочерние <see cref="Node3D"/> — точки появления врагов.</summary>
    [Export] private Node3D _spawnPoints = null!;

    /// <summary>Точка старта героя. Задана в сцене арены.</summary>
    public Node3D HeroStart => _heroStart;

    /// <summary>Узел точек появления врагов: его дочерние узлы — сами точки. Задан в сцене арены.</summary>
    public Node3D SpawnPoints => _spawnPoints;
}
