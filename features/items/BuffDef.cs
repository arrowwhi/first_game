using System;
using System.Linq;
using Game.Core.Items;
using Godot;

namespace Game.Items;

/// <summary>
/// Временное усиление с арены (DESIGN.md, 8): вид, длительность и изменения характеристик героя.
/// Экземпляры лежат в data/loot/buffs/, список усилений задаёт сцена <c>loot_controller.tscn</c>.
/// В Core уходит через <see cref="ToSpec"/> как <see cref="BuffSpec"/>. Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class BuffDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Какой вид усиления описывает. В .tres хранится числом (<see cref="BuffKind"/>).</summary>
    [Export] public BuffKind Kind { get; set; } = BuffKind.DoubleDamage;

    /// <summary>Сколько секунд действует.</summary>
    [Export] public float Duration { get; set; } = 10f;

    /// <summary>Изменения характеристик героя на время действия.</summary>
    [Export] public Godot.Collections.Array<BuffEffectDef> Effects { get; set; } = new();

    /// <summary>Запись для Core. Неверные значения или пустой элемент дают исключение конструктора <see cref="BuffSpec"/>.</summary>
    public BuffSpec ToSpec()
    {
        // Пустой элемент массива уходит в запись как null: его отвергнет конструктор BuffSpec.
        if (Effects.Any(e => e == null))
            throw new InvalidOperationException($"{ResourcePath}: пустой элемент в Effects.");
        return new BuffSpec(Kind, Duration, Effects.Select(e => e.ToSpec()));
    }
}
