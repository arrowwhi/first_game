using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Player;

/// <summary>
/// Стартовые числа героя: базы четырёх основных характеристик, правила производных и стартовая пара оружия.
/// Экземпляр лежит в data/heroes/, герой получает его через поле _def. Во время игры только читается.
/// </summary>
[GlobalClass]
public partial class HeroDef : Resource
{
    /// <summary>Имя файла .tres без расширения. После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    [ExportGroup("Основные характеристики")]
    [Export] public float Strength { get; set; }
    [Export] public float Agility { get; set; }
    [Export] public float Intelligence { get; set; }
    [Export] public float Endurance { get; set; }

    /// <summary>Как производные считаются из основных.</summary>
    [ExportGroup("")]
    [Export] public StatRulesDef? StatRules { get; set; }

    /// <summary>
    /// Стартовое оружие в слотах 1 и 2. Пустой слот — null. Герой создаёт оба из WeaponDef.WeaponScene в _Ready,
    /// в руках оружие слота 1 (если он пуст — слота 2). До шага 9 (экипировка) пара задаётся здесь.
    /// </summary>
    [ExportGroup("Оружие")]
    [Export] public WeaponDef? Weapon1 { get; set; }
    [Export] public WeaponDef? Weapon2 { get; set; }

    /// <summary>
    /// Неуязвимость после воскрешения дополнительной жизнью, с (DESIGN.md, 4: 2–3 секунды). Урон в это время не проходит.
    /// </summary>
    [ExportGroup("Дополнительная жизнь")]
    [Export] public float ReviveInvulnerability { get; set; } = 2.5f;
}
