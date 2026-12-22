using Godot;

namespace Game.Items;

/// <summary>
/// Одна строка карты добычи <see cref="LootTableMapDef"/>: Id врага и его таблица. Живёт подресурсом внутри карты
/// (data/loot/loot_map.tres), своего файла и своего Id у неё нет. Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class LootTableEntryDef : Resource
{
    /// <summary>Id врага: <c>EnemyDef.Id</c>, то есть имя его файла в data/enemies/ без расширения.</summary>
    [Export] public string EnemyId { get; set; } = "";

    /// <summary>Таблица добычи этого врага.</summary>
    [Export] public LootTableDef? Table { get; set; }
}
