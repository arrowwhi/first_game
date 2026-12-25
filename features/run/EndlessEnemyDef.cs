using Game.Core.Progression;
using Game.Enemies;
using Godot;

namespace Game.Run;

/// <summary>
/// Враг бесконечного режима (PLAN.md, шаг 14): сцена врага, цена из бюджета комнаты, глубина появления и роль.
/// Вложенный подресурс файла правил (<c>endless_rules.tres</c>), своего файла и своего Id у записи нет:
/// Id врага — <c>EnemyDef.Id</c> из корня сцены (<see cref="ReadEnemyId"/>).
/// </summary>
/// <remarks>
/// Ссылка — на сцену, а не на EnemyDef, по той же причине, что у <see cref="WaveGroupDef"/>: врага создаёт сцена,
/// а сам EnemyDef своей сцены не знает.
/// </remarks>
[GlobalClass]
public partial class EndlessEnemyDef : Resource
{
    /// <summary>Сцена врага; её корень — <see cref="Enemy"/> с заданным EnemyDef.</summary>
    [Export] public PackedScene? EnemyScene { get; set; }

    /// <summary>Цена из бюджета комнаты; больше нуля.</summary>
    [Export] public int Cost { get; set; } = 1;

    /// <summary>Глубина (номер комнаты с 1), с которой враг может появиться; не меньше 1.</summary>
    [Export] public int MinDepth { get; set; } = 1;

    /// <summary>Роль: 1 — обычный, 2 — элита, 3 — босс (<see cref="EndlessEnemyRole"/>, в .tres хранится число).</summary>
    [Export] public EndlessEnemyRole Role { get; set; } = EndlessEnemyRole.Regular;

    /// <summary>
    /// Id врага из корня сцены (<c>EnemyDef.Id</c>). Пусто, если сцена не задана, её корень не <see cref="Enemy"/>
    /// или у него нет EnemyDef. Создаёт копию сцены и сразу удаляет: звать при подготовке захода, а не каждый кадр.
    /// </summary>
    public string ReadEnemyId()
    {
        if (EnemyScene == null)
            return "";

        Node root = EnemyScene.Instantiate();
        string id = root is Enemy { Def: { } def } ? def.Id : "";
        // Копия ни разу не была в дереве: удаляем сразу (в C++ — delete).
        root.Free();
        return id;
    }
}
