using Game.Core.Combat;
using Godot;

namespace Game.Player;

/// <summary>
/// Числа щита героя: сектор блока, восстановление прочности, пробитие и замедление с поднятым щитом.
/// Максимальной прочности здесь нет: её даёт характеристика ShieldDurability (от Силы).
/// Экземпляр лежит в data/shields/, щит получает его через поле _def. Во время игры только читается.
/// Щит-предмет ссылается на ShieldDef из своей базы (ItemBaseDef.Shield); в заходе его задаёт герою связка с профилем.
/// Без связки (тестовые сцены) у героя щит из сцены hero.tscn.
/// </summary>
[GlobalClass]
public partial class ShieldDef : Resource
{
    /// <summary>Имя файла .tres без расширения. После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Полный угол сектора блока перед героем, градусы.</summary>
    [Export(PropertyHint.Range, "1,360,1")] public float BlockAngle { get; set; } = 120f;

    /// <summary>Через сколько секунд с опущенным щитом начинается восстановление прочности.</summary>
    [Export] public float RegenDelay { get; set; } = 2f;

    /// <summary>Сколько прочности восстанавливается за секунду.</summary>
    [Export] public float RegenPerSecond { get; set; } = 10f;

    /// <summary>Сколько секунд пробитый щит недоступен.</summary>
    [Export] public float BreakDuration { get; set; } = 3f;

    /// <summary>Во сколько раз меняется скорость бега с поднятым щитом: 0,5 — вдвое медленнее.</summary>
    [Export] public float MoveSpeedFactor { get; set; } = 0.5f;

    /// <summary>Запись правил для Core. Неверные числа — исключение ArgumentOutOfRangeException из ShieldRules.</summary>
    public ShieldRules ToSpec() => new(BlockAngle, RegenDelay, RegenPerSecond, BreakDuration);
}
