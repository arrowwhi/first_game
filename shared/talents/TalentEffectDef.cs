using System.Collections.Generic;
using Godot;

namespace Game.Shared;

/// <summary>
/// Что узел дерева талантов делает в бою (<see cref="TalentNodeDef.Effect"/>). Здесь только общее для всех слоёв:
/// какие числа узла эффект читает. Сам эффект создаёт наследник из способностей (<c>RunTalentEffectDef</c>): shared
/// о бое не знает, а дерево должно лежать здесь, его показывает лагерь.
/// </summary>
// abstract — как класс с чисто виртуальными функциями в C++: в .tres записан скрипт конкретного наследника.
[GlobalClass]
public abstract partial class TalentEffectDef : Resource
{
    /// <summary>Имена чисел узла (<see cref="TalentNodeDef.Values"/>), без которых эффект работать не может.</summary>
    public virtual IReadOnlyList<string> RequiredValues => [];
}
