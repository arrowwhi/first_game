using Godot;

namespace Game.Enemies;

/// <summary>
/// Числа босса: всё из <see cref="EnemyDef"/> (обычный удар мечом — общие поля атаки), числа рывка
/// (<see cref="IDashDef"/>), удара по площади (<see cref="IAreaAttackDef"/>), призыва и выбора приёма.
/// Экземпляр — data/enemies/skeleton_boss.tres.
/// </summary>
// Один базовый класс и два интерфейса: в C# класс наследует только один класс, но сколько угодно интерфейсов
// (в C++ это было бы множественное наследование от абстрактных классов без полей).
// Свойства с get; set; закрывают свойства интерфейсов только для чтения, сеттер нужен редактору для .tres.
[GlobalClass]
public partial class BossDef : EnemyDef, IDashDef, IAreaAttackDef
{
    [ExportGroup("Рывок")]
    [Export] public float DashWindup { get; set; } = 0.8f;
    [Export] public float DashSpeed { get; set; } = 15f;
    [Export] public float DashMinRange { get; set; } = 4.5f;
    [Export] public float DashMaxRange { get; set; } = 11f;
    [Export] public float DashDamage { get; set; } = 35f;
    [Export] public float DashRecovery { get; set; } = 1.4f;
    [Export] public float DashCooldown { get; set; } = 7f;

    /// <summary>Сцена удара, её корень — AreaStrike. У босса своя наследуемая сцена с зелёным кругом.</summary>
    [ExportGroup("Удар по площади")]
    [Export] public PackedScene? AreaScene { get; set; }
    [Export] public float AreaRange { get; set; } = 14f;
    [Export] public float AreaWindup { get; set; } = 0.9f;

    /// <summary>
    /// Активная фаза для одного круга, с при скорости атаки 1. У серии к ней прибавляется
    /// (число кругов − 1) × <see cref="AreaSeriesInterval"/>.
    /// </summary>
    [Export] public float AreaActiveTime { get; set; } = 0.3f;
    /// <summary>
    /// Стойка после серии до выхода из каста, с при скорости атаки 1 (у общего AreaAttackState это «пауза до
    /// следующего каста»). Не меньше AreaDelay: последний круг срабатывает, пока босс стоит.
    /// Как часто босс кастует, задаёт <see cref="AreaRecastDelay"/>.
    /// </summary>
    [Export] public float AreaCooldown { get; set; } = 1.2f;
    [Export] public float AreaDamage { get; set; } = 25f;
    [Export] public float AreaRadius { get; set; } = 2.2f;
    [Export] public float AreaDelay { get; set; } = 1.1f;

    /// <summary>Сколько кругов ставит один каст: каждый — в точку, где цель стоит в момент его появления.</summary>
    [Export] public int AreaSeriesCount { get; set; } = 3;

    /// <summary>Сколько кругов за каст во второй фазе (здоровье не больше <see cref="EnragedHealthFraction"/>).</summary>
    [Export] public int AreaSeriesCountEnraged { get; set; } = 5;

    /// <summary>Пауза между кругами серии, с при скорости атаки 1.</summary>
    [Export] public float AreaSeriesInterval { get; set; } = 0.45f;

    /// <summary>
    /// От начала каста до следующего каста, с. Держит выбор приёма (BossChaseState): общий AreaAttackState
    /// после AreaCooldown готов сразу, а босс между кастами бегает и бьёт.
    /// </summary>
    [Export] public float AreaRecastDelay { get; set; } = 7f;

    /// <summary>Кого призывать: сцена врага, её корень — Enemy. Создаёт врагов тот, кто исполняет SummonRequested.</summary>
    [ExportGroup("Призыв")]
    [Export] public PackedScene? SummonScene { get; set; }

    /// <summary>Сколько врагов просить за один призыв. Лимит одновременно живых держит исполнитель призыва.</summary>
    [Export] public int SummonCount { get; set; } = 3;

    /// <summary>Радиус кольца вокруг босса, на котором появляются призванные, м.</summary>
    [Export] public float SummonRadius { get; set; } = 3f;

    /// <summary>Подготовка: босс стоит с жестом призыва, на полу растёт круг до кольца появления, с.</summary>
    [Export] public float SummonWindup { get; set; } = 1.5f;

    /// <summary>Пауза после призыва, с.</summary>
    [Export] public float SummonRecovery { get; set; } = 0.8f;

    /// <summary>От начала подготовки до следующего призыва, с.</summary>
    [Export] public float SummonCooldown { get; set; } = 14f;

    /// <summary>То же во второй фазе, с.</summary>
    [Export] public float SummonCooldownEnraged { get; set; } = 9f;

    /// <summary>Через сколько секунд жизни босса доступен первый призыв.</summary>
    [Export] public float SummonFirstDelay { get; set; } = 5f;

    /// <summary>Пауза после любого приёма (рывок, удар по площади, призыв) до следующего приёма, с. Обычный удар она не держит.</summary>
    [ExportGroup("Выбор приёма")]
    [Export] public float SpecialGap { get; set; } = 1f;

    /// <summary>Вторая фаза — когда здоровье не больше этой доли максимума: чаще призыв, длиннее серия кругов.</summary>
    [Export] public float EnragedHealthFraction { get; set; } = 0.5f;

    /// <summary>Вторая фаза у этого здоровья: доля текущего от максимума не больше <see cref="EnragedHealthFraction"/>.</summary>
    public bool IsEnraged(float current, float max) => max > 0f && current <= max * EnragedHealthFraction;
}
