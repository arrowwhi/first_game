using Game.Core.Combat;
using Godot;

namespace Game.Shared;

/// <summary>
/// Откуда пришёл удар по зоне получения урона: точка (атакующий или снаряд), характеристики атакующего и тип оружия,
/// если они известны. Передаёт зона атаки (<see cref="HitboxComponent"/>) в <see cref="HurtboxComponent.TakeHitFrom"/>,
/// а та — перехватчику (<see cref="IHitGuard.FilterHit"/>). По характеристикам атакующего способность находит,
/// кому вернуть урон (шипы на щите, шаг 8).
/// </summary>
// readonly record struct — неизменяемая структура-значение, как struct с const-полями в C++.
// Параметры со значением по умолчанию: new HitSource(position) — источник, о котором известна только точка.
public readonly record struct HitSource(Vector3 Position, StatsComponent? Attacker = null, WeaponType? WeaponType = null);
