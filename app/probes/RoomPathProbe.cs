using System.Collections.Generic;
using Game.Arenas;
using Game.Core.Rooms;
using Game.Run;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценария полного пути (checks/run/full_path.gd): проходит цепочку комнат бесконечного уровня без сцены,
/// тем же планировщиком Core и с тем же зерном, что поток комнат (<see cref="RoomFlowController.Setup"/>), и подбирает
/// зерно, при котором в первых комнатах есть комнаты с 2, 3 и 4 дверями. Бот сценария уходит через первый выход
/// комнаты (порядок выходов плана: север, восток, запад) — проба идёт тем же путём: от выбранного выхода зависит
/// вход следующей комнаты, а с ним и число её дверей. Что предсказание совпало с настоящим заходом, сценарий
/// проверяет сам. Не автозагрузка и ни в одной сцене не стоит: сценарий создаёт её сам.
/// </summary>
public partial class RoomPathProbe : RefCounted
{
    /// <summary>
    /// Число дверей (вход и выходы) комнат 1..<paramref name="rooms"/> при зерне потока <paramref name="seed"/>,
    /// если уходить через первый выход. Пустой массив — у уровня нет комнат или правил, набор неверен, зерно 0.
    /// </summary>
    public Godot.Collections.Array<int> DoorCounts(LevelDef level, int seed, int rooms)
    {
        var counts = new Godot.Collections.Array<int>();
        if (seed == 0 || rooms < 1 || level.Rooms is not { } pool || level.Endless is not { } endless)
            return counts;
        if (pool.Validate(endless.ExitCountWeights).Count > 0)
            return counts;

        // Как в RoomFlowController.Setup: набор, веса числа выходов и System.Random с тем же зерном.
        var planner = new RoomPlanner(pool.ToSpecs(), new List<float>(endless.ExitCountWeights), new System.Random(seed));
        RoomPlan plan = planner.First(KindAt(endless, 2));
        counts.Add(1 + plan.Exits.Count);
        for (int depth = 2; depth <= rooms; depth++)
        {
            plan = planner.Next(plan, plan.Exits[0].Side, depth, KindAt(endless, depth), KindAt(endless, depth + 1));
            counts.Add(1 + plan.Exits.Count);
        }

        return counts;
    }

    /// <summary>
    /// Первое зерно из 1..<paramref name="maxSeed"/>, при котором среди комнат 1..<paramref name="rooms"/> есть комнаты
    /// с 2, 3 и 4 дверями (<see cref="DoorCounts"/>); 0 — такого зерна нет.
    /// </summary>
    public int FindSeed(LevelDef level, int rooms, int maxSeed)
    {
        for (int seed = 1; seed <= maxSeed; seed++)
        {
            Godot.Collections.Array<int> counts = DoorCounts(level, seed, rooms);
            if (counts.Contains(2) && counts.Contains(3) && counts.Contains(4))
                return seed;
        }

        return 0;
    }

    // Вид комнаты по глубине — правило EndlessRules.IsBossRoom (как KindAt потока комнат).
    private static RoomKind KindAt(EndlessRulesDef endless, int depth) =>
        endless.BossPeriod > 0 && depth % endless.BossPeriod == 0 ? RoomKind.Boss : RoomKind.Combat;
}
