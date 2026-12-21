using Godot;

namespace Game.Enemies;

/// <summary>
/// Числа одного вида врага: здоровье, движение, удар, отклик на попадание.
/// Экземпляры лежат в data/enemies/, сцена врага получает свой через поле _def у Enemy.
/// Во время игры только читается: ресурс общий для всех врагов этого вида.
/// </summary>
[GlobalClass] // класс появляется в редакторе как тип ресурса: «Новый ресурс» → EnemyDef
public partial class EnemyDef : Resource
{
    /// <summary>Имя файла .tres без расширения. После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    [ExportGroup("Здоровье")]
    [Export] public float MaxHealth { get; set; } = 30f;

    /// <summary>Скорость бега к цели, м/с.</summary>
    [ExportGroup("Движение")]
    [Export] public float MoveSpeed { get; set; } = 5f;

    /// <summary>Скорость поворота корпуса, градусы в секунду.</summary>
    [Export] public float TurnSpeed { get; set; } = 720f;

    /// <summary>Урон одного удара (уходит в HitboxComponent.Damage).</summary>
    [ExportGroup("Удар")]
    [Export] public float AttackDamage { get; set; } = 10f;

    /// <summary>Расстояние по горизонтали от центра врага до центра цели, с которого начинается удар, м.</summary>
    [Export] public float AttackRange { get; set; } = 1.4f;

    /// <summary>Замах: от начала удара до включения зоны атаки, с. Согласуется с анимацией удара.</summary>
    [Export] public float AttackWindup { get; set; } = 0.45f;

    /// <summary>Сколько зона атаки остаётся включённой, с.</summary>
    [Export] public float AttackActiveTime { get; set; } = 0.2f;

    /// <summary>Пауза после выключения зоны атаки до следующего удара, с.</summary>
    [Export] public float AttackCooldown { get; set; } = 1f;

    /// <summary>Начальная скорость отброса от атакующего, м/с. К концу оглушения спадает до нуля.</summary>
    [ExportGroup("Отклик на удар")]
    [Export] public float KnockbackSpeed { get; set; } = 6f;

    /// <summary>Оглушение после попадания: враг отлетает и не действует, с. Прерывает замах.</summary>
    [Export] public float HitStunDuration { get; set; } = 0.25f;
}
