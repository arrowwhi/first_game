using Game.Core.Items;
using Game.Core.Stats;
using Godot;

namespace Game.Items;

/// <summary>
/// Один случайный бонус предмета: какую характеристику меняет, как и в каком диапазоне на уровне предмета 1.
/// Экземпляры лежат в data/items/affixes/, наборы по слотам собирает <see cref="ItemDatabaseDef"/>.
/// Один ресурс может стоять в нескольких наборах. В Core уходит через <see cref="ToSpec"/> как <see cref="AffixSpec"/>.
/// Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class AffixDef : Resource
{
    /// <summary>Имя файла .tres без расширения. Его пишет сохранение: после появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>
    /// Короткое название для интерфейса («Сила», «Скорость атаки»). В отличие от <see cref="Id"/>, его можно
    /// менять когда угодно: сохранение ссылается на Id, а не на название. Пустое — интерфейс покажет Id.
    /// </summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>Какую характеристику меняет. В .tres хранится числом (<see cref="StatId"/>).</summary>
    [Export] public StatId Stat { get; set; } = StatId.Strength;

    /// <summary>Прибавка (1) или процент (2). В .tres хранится числом.</summary>
    [Export] public ModifierKind Kind { get; set; } = ModifierKind.Flat;

    /// <summary>Нижняя граница значения на уровне предмета 1. У процента — доля: 0,05 = +5%.</summary>
    [Export] public float Min { get; set; }

    /// <summary>Верхняя граница значения на уровне предмета 1, не меньше <see cref="Min"/>.</summary>
    [Export] public float Max { get; set; }

    /// <summary>Запись для Core. Неверные значения дают исключение конструктора <see cref="AffixSpec"/>.</summary>
    public AffixSpec ToSpec() => new(Id, Stat, Kind, Min, Max);
}
