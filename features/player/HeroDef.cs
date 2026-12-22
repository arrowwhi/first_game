using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Player;

/// <summary>
/// Числа героя по умолчанию: правила производных, правила уровней (из них стартовые основные) и стартовая пара оружия.
/// Экземпляр лежит в data/heroes/, герой получает его через поле _def. Во время игры только читается.
/// <para>
/// В заходе характеристики, оружие и щит героя берутся из профиля (связка <c>HeroProfileBinder</c>), а этот ресурс —
/// то, с чем герой стоит без связки: в тестовых сценах и при прямом запуске сцены героя.
/// Стартовые основные героя без профиля берутся из <see cref="LevelRulesDef"/> (<c>data/progression/</c>),
/// своих чисел основных здесь нет. У профиля база другая: её задаёт класс героя (<c>HeroClassDef</c>, шаг 13).
/// </para>
/// </summary>
[GlobalClass]
public partial class HeroDef : Resource
{
    /// <summary>Имя файла .tres без расширения. После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Как производные считаются из основных. Тот же файл, что в <see cref="ProfileRulesDef.Stats"/>.</summary>
    [Export] public StatRulesDef? StatRules { get; set; }

    /// <summary>
    /// Правила уровней героя: отсюда стартовые основные (Сила, Ловкость, Интеллект, Выносливость) без связки
    /// с профилем. Тот же файл, что в <see cref="ProfileRulesDef.Levels"/>.
    /// </summary>
    [Export] public LevelRulesDef? Levels { get; set; }

    /// <summary>
    /// Оружие в слотах 1 и 2 без связки с профилем. Пустой слот — null. Герой создаёт оба из WeaponDef.WeaponScene
    /// в _Ready, в руках оружие слота 1 (если он пуст — слота 2). В заходе связка заменяет его надетым из профиля.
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
