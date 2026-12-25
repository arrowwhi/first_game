using Game.Arenas;
using Godot;
using Godot.Collections;

namespace Game.Run;

/// <summary>
/// Уровень: волны подряд, по DESIGN.md их десять. Экземпляры лежат в data/levels/&lt;уровень&gt;/.
/// Победа в заходе — пройдена последняя волна списка. Во время игры только читается.
/// Шаг 14: источник волн — ровно один: список <see cref="Waves"/> (арена, 10 волн) либо правила бесконечного режима
/// <see cref="Endless"/> (волна на каждую комнату, победы нет). Геометрия — арена <see cref="Arena"/> либо набор
/// комнат <see cref="Rooms"/>.
/// </summary>
[GlobalClass]
public partial class LevelDef : Resource
{
    /// <summary>Имя файла .tres без расширения (level_01). После появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>
    /// Сцена арены уровня (шаг 14): её корень — скрипт <c>Game.Arenas.Arena</c> с точкой старта героя и точками
    /// появления врагов. Её ставит под узел Stage корень захода Main. Тип поля — PackedScene: в инспекторе
    /// нельзя потребовать корень определённого класса, проверяет его Main при постановке.
    /// </summary>
    [Export] public PackedScene? Arena { get; set; }

    /// <summary>
    /// Набор комнат (шаг 14): если задан, уровень идёт цепочкой комнат через <c>RoomFlowController</c>, а не на арене.
    /// Тогда <see cref="Arena"/> не нужна. Пока комнаты бывают только у бесконечного режима (<see cref="Endless"/>).
    /// </summary>
    [Export] public RoomPoolDef? Rooms { get; set; }

    /// <summary>
    /// Правила бесконечного режима (шаг 14): если заданы, волны строятся по глубине из них, а список
    /// <see cref="Waves"/> должен быть пуст. Победы нет, заход кончается смертью.
    /// </summary>
    [Export] public EndlessRulesDef? Endless { get; set; }

    /// <summary>Волны по порядку. Явный список, а не сканирование папки: порядок и состав видны в одном файле.</summary>
    [Export] public Array<WaveDef> Waves { get; set; } = new();

    /// <summary>
    /// За сколько секунд до появления врага подсвечивается место (DESIGN.md, раздел 7), с.
    /// Столько маркер WaveSpawner стоит в точке, прежде чем в ней появится враг. Не меньше 0.
    /// </summary>
    [Export] public float SpawnWarningTime { get; set; } = 1f;

    /// <summary>
    /// Сколько призванных врагов (призыв босса) может быть живо одновременно, вместе с ещё не появившимися.
    /// Лишние из просьбы о призыве не создаются. Держит WaveSpawner.
    /// </summary>
    [Export] public int MaxAliveSummoned { get; set; } = 6;

    /// <summary>
    /// Перед какими волнами (номера с 1) идёт выбор применяемой способности (DESIGN.md, 6.5): по умолчанию
    /// перед волной 1 и перед волной 4, то есть после волны 3. Выбор применяемой идёт в перерыве раньше обычного выбора.
    /// Номера вне уровня ничего не дают.
    /// </summary>
    // new() { 1, 4 } — инициализатор коллекции: создать массив и добавить элементы, как {1, 4} у std::vector.
    [Export] public Array<int> ActiveChoiceBeforeWaves { get; set; } = new() { 1, 4 };

    /// <summary>
    /// Какую долю максимума здоровья герой восстанавливает в перерыве после пройденной волны (DESIGN.md, 4): 0,3 — 30%.
    /// Не выше максимума; перед волной 1 и после последней волны лечения нет. Не меньше 0.
    /// </summary>
    [Export] public float IntermissionHealFraction { get; set; } = 0.3f;
}
