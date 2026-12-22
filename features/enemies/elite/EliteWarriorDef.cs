using Godot;

namespace Game.Enemies;

/// <summary>
/// Числа усиленного воина: всё из <see cref="EnemyDef"/> и числа рывка (<see cref="IDashDef"/>).
/// Экземпляр — data/enemies/elite_warrior.tres.
/// </summary>
// Свойства с get; set; закрывают свойства интерфейса только для чтения: как переопределение
// чисто виртуального геттера в C++, а сеттер нужен редактору, чтобы записать значение из .tres.
[GlobalClass]
public partial class EliteWarriorDef : EnemyDef, IDashDef
{
    [ExportGroup("Рывок")]
    [Export] public float DashWindup { get; set; } = 0.9f;
    [Export] public float DashSpeed { get; set; } = 14f;
    [Export] public float DashMinRange { get; set; } = 4f;
    [Export] public float DashMaxRange { get; set; } = 9f;
    [Export] public float DashDamage { get; set; } = 30f;
    [Export] public float DashRecovery { get; set; } = 1.2f;
    [Export] public float DashCooldown { get; set; } = 5f;
}
