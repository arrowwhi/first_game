using Godot;

namespace Game.Shared;

/// <summary>
/// Приём воина: блок щитом, пока зажата ПКМ (DESIGN.md, 5). Своих чисел нет: сектор, восстановление и пробитие —
/// в ShieldDef надетого щита-предмета, прочность — характеристика ShieldDurability. Ресурс только говорит герою, что
/// ПКМ поднимает щит.
/// </summary>
[GlobalClass]
public partial class ShieldBlockMoveDef : HeroMoveDef
{
}
