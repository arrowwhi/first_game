using System.Collections.Generic;
using Game.Core.Stats;
using Godot;

namespace Game.Shared;

/// <summary>
/// Приём героя на ПКМ (действие block, DESIGN.md, 6.6): общая часть ресурсов приёмов. Сам по себе не используется —
/// класс героя (<see cref="HeroClassDef.SecondaryMove"/>) ссылается на наследника: <see cref="ShieldBlockMoveDef"/>,
/// <see cref="DodgeRollMoveDef"/> или <see cref="BarrierMoveDef"/>. Какой узел героя включить, герой решает по типу
/// ресурса, а не по номеру класса: новый класс выбирает приём файлом, без правки кода. Новый вид приёма — новый
/// наследник и свой узел у героя.
/// <para>
/// Лежит в shared/, потому что на него ссылается <see cref="HeroClassDef"/> (shared/ не видит фичу героя).
/// Экземпляры — в data/moves/. Во время игры только читается.
/// </para>
/// </summary>
[GlobalClass]
public partial class HeroMoveDef : Resource
{
    /// <summary>Имя файла .tres без расширения.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Название для интерфейса («Перекат»). Пустое — интерфейс покажет Id.</summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>Имя для интерфейса: <see cref="DisplayName"/>, а если оно пустое — <see cref="Id"/>.</summary>
    public string Title => string.IsNullOrWhiteSpace(DisplayName) ? Id : DisplayName;

    /// <summary>
    /// Производные героя, которые читает узел этого приёма (у барьера — BarrierCapacity). Уходят в
    /// <c>HeroClassSpec.MoveStats</c> через <see cref="HeroClassDef.ToSpec"/>; по ним лагерь показывает классу только
    /// нужные строки (<c>ClassStatRelevance</c>). Это не данные баланса, а свойство вида приёма: какую характеристику
    /// читает узел, решает его код, поэтому список задаёт тип ресурса, а не поле в .tres. Своих характеристик нет —
    /// пусто (перекат; блок щитом — прочность щита идёт от слота щита).
    /// </summary>
    public virtual IReadOnlyList<StatId> UsedStats => [];
}
