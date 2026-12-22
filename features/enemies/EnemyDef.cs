using Game.Shared;
using Godot;

namespace Game.Enemies;

/// <summary>
/// Числа одного вида врага: характеристики, движение, удар, отклик на попадание.
/// Здоровье, скорость бега, броня и скорость атаки — характеристики: их считает StatBlock по StatRules и основным.
/// Экземпляры лежат в data/enemies/, сцена врага получает свой через поле _def у Enemy.
/// Во время игры только читается: ресурс общий для всех врагов этого вида.
/// </summary>
[GlobalClass] // класс появляется в редакторе как тип ресурса: «Новый ресурс» → EnemyDef
public partial class EnemyDef : Resource
{
    /// <summary>Имя файла .tres без расширения. После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    [ExportGroup("Характеристики")]
    [Export] public float Strength { get; set; }
    [Export] public float Agility { get; set; }
    [Export] public float Intelligence { get; set; }
    [Export] public float Endurance { get; set; }

    /// <summary>Как производные (здоровье, броня, скорость бега, скорость атаки…) считаются из основных.</summary>
    [Export] public StatRulesDef? StatRules { get; set; }

    /// <summary>Скорость поворота корпуса, градусы в секунду.</summary>
    [ExportGroup("Движение")]
    [Export] public float TurnSpeed { get; set; } = 720f;

    /// <summary>Урон оружия врага: до усиления Силой, крита и брони цели (уходит в HitboxComponent.Damage).</summary>
    [ExportGroup("Удар")]
    [Export] public float AttackDamage { get; set; } = 10f;

    /// <summary>Расстояние по горизонтали от центра врага до центра цели, с которого начинается удар, м.</summary>
    [Export] public float AttackRange { get; set; } = 1.4f;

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
}
