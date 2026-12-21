namespace Game.Shared;

/// <summary>
/// Битовые маски слоёв 3D-физики. Имена слоёв заданы в project.godot, раздел [layer_names].
/// Слой отвечает на вопрос «кто я», маска на вопрос «кого ищу».
/// </summary>
public static class Layers
{
    // Слой номер N в редакторе — это бит N−1. Маски складываются через |: Layers.World | Layers.Enemy.
    public const uint World = 1u << 0;
    public const uint Hero = 1u << 1;
    public const uint Enemy = 1u << 2;
    public const uint HeroHurtbox = 1u << 3;
    public const uint EnemyHurtbox = 1u << 4;
    public const uint Pickup = 1u << 5;
}
