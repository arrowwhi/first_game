using System.Collections.Generic;
using Game.Core.Stats;
using Game.Shared;
using Godot;

namespace Game.Enemies;

/// <summary>
/// Числа одного вида врага: характеристики, движение, дистанции, атака, отклик на попадание.
/// Здоровье, скорость бега, броня и скорость атаки — характеристики: их считает StatBlock по StatRules и основным.
/// Правила характеристик у всех врагов общие (data/stats/enemy_stat_rules.tres), а скорость бега и броня у каждого
/// вида свои: поля <see cref="MoveSpeed"/> и <see cref="Armor"/> заменяют эти два правила (<see cref="BuildStatRules"/>).
/// Экземпляры лежат в data/enemies/, сцена врага получает свой через поле _def у Enemy.
/// Во время игры только читается: ресурс общий для всех врагов этого вида.
/// Числа, нужные одному виду врага (скорость снаряда стрелка, радиус удара мага), — в наследнике
/// в папке этого врага, как MeleeWeaponDef у WeaponDef: <c>ArcherDef : EnemyDef</c>.
/// </summary>
// Наследник ресурса работает как наследник класса в C++: поле _def типа EnemyDef примет и ArcherDef,
// а в .tres записан скрипт конкретного наследника.
[GlobalClass] // класс появляется в редакторе как тип ресурса: «Новый ресурс» → EnemyDef
public partial class EnemyDef : Resource
{
    /// <summary>Имя файла .tres без расширения. После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>Имя для интерфейса: подпись полоски здоровья босса. Черновое поле, пока его никто не показывает.</summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>Босс: HUD показывает для него большую полоску здоровья с DisplayName. Черновое поле, шаг 7.</summary>
    [Export] public bool IsBoss { get; set; }

    /// <summary>Элита: полоска здоровья над головой у неё крупнее и в заметной рамке (HUD, EnemyHealthBars).</summary>
    [Export] public bool IsElite { get; set; }

    [ExportGroup("Характеристики")]
    [Export] public float Strength { get; set; }
    [Export] public float Agility { get; set; }
    [Export] public float Intelligence { get; set; }
    [Export] public float Endurance { get; set; }

    /// <summary>
    /// Как производные (здоровье, скорость атаки…) считаются из основных. Обычно общие правила врагов.
    /// Правила MoveSpeed и Armor из них не действуют: их базы задают <see cref="MoveSpeed"/> и <see cref="Armor"/>.
    /// </summary>
    [Export] public StatRulesDef? StatRules { get; set; }

    /// <summary>Скорость бега, м/с: база характеристики MoveSpeed этого вида врага, без связи с основными.</summary>
    [Export] public float MoveSpeed { get; set; } = 5f;

    /// <summary>Броня: база характеристики Armor этого вида врага, без связи с основными.</summary>
    [Export] public float Armor { get; set; } = 5f;

    /// <summary>Скорость поворота корпуса, градусы в секунду.</summary>
    [ExportGroup("Движение")]
    [Export] public float TurnSpeed { get; set; } = 720f;

    /// <summary>Расстояние по горизонтали от центра врага до центра цели, с которого начинается атака, м.</summary>
    [ExportGroup("Дистанция")]
    [Export] public float AttackRange { get; set; } = 1.4f;

    /// <summary>
    /// Держание дистанции (KeepDistanceState): ближе этого враг перестаёт подходить и стоит, м.
    /// 0 — не держит дистанцию, идёт вплотную. Нужно стрелку и магу.
    /// </summary>
    [Export] public float PreferredRange { get; set; }

    /// <summary>Держание дистанции: ближе этого враг отходит от цели, м. 0 — не отходит.</summary>
    [Export] public float MinRange { get; set; }

    /// <summary>Урон оружия врага: до усиления Силой, крита и брони цели (уходит в HitboxComponent.Damage).</summary>
    [ExportGroup("Атака")]
    [Export] public float AttackDamage { get; set; } = 10f;

    /// <summary>Замах: от начала удара до включения зоны атаки, с, при скорости атаки 1. Согласуется с анимацией удара.</summary>
    [Export] public float AttackWindup { get; set; } = 0.45f;

    /// <summary>Сколько зона атаки остаётся включённой, с, при скорости атаки 1.</summary>
    [Export] public float AttackActiveTime { get; set; } = 0.2f;

    /// <summary>Пауза после выключения зоны атаки до следующего удара, с, при скорости атаки 1.</summary>
    [Export] public float AttackCooldown { get; set; } = 1f;

    /// <summary>Начальная скорость отброса от атакующего, м/с. К концу оглушения спадает до нуля.</summary>
    [ExportGroup("Отклик на удар")]
    [Export] public float KnockbackSpeed { get; set; } = 6f;

    /// <summary>Оглушение после попадания: враг отлетает и не действует, с. Прерывает замах.</summary>
    [Export] public float HitStunDuration { get; set; } = 0.25f;

    /// <summary>
    /// Правила характеристик для Core: правила <see cref="StatRules"/>, в которых базы MoveSpeed и Armor заменены
    /// полями этого вида врага. Так у всех врагов один файл правил, а скорость и броня — в данных самого врага.
    /// <see cref="StatRules"/> должен быть задан: его проверяет Enemy до вызова.
    /// </summary>
    public StatRules BuildStatRules()
    {
        StatRules shared = StatRules!.ToSpec();
        var derived = new Dictionary<StatId, DerivedStatRule>();
        // Enum.GetValues<T>() — все значения перечисления; в C++ такого нет, обычно пишут массив вручную.
        foreach (StatId id in System.Enum.GetValues<StatId>())
        {
            if (id.IsDerived())
                derived[id] = shared.For(id);
        }
        derived[StatId.MoveSpeed] = new DerivedStatRule(MoveSpeed);
        derived[StatId.Armor] = new DerivedStatRule(Armor);
        return new StatRules(derived);
    }
}
