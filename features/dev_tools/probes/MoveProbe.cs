using Game.Abilities;
using Game.Run;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Проба сценариев приёмов на ПКМ (checks/player/, шаг 13): события боя захода (тип RunCombatEvents из GDScript не
/// виден) и перехватчик зоны получения урона (свойство интерфейсного типа GDScript тоже не видит). Сценарий создаёт
/// её сам через load(...).new().
/// </summary>
public partial class MoveProbe : Node
{
    public int DodgeStarts;
    public int BarrierRaises;
    public int BarrierAbsorbs;
    public int BarrierBreaks;
    public int Blocks;
    public float LastBarrierLeft = -1f;

    /// <summary>Подписаться на события боя захода: перекат, барьер и «при блоке».</summary>
    public void Watch(RunController run)
    {
        RunCombatEvents events = run.CombatEvents;
        events.DodgeStarted += (_, _) => DodgeStarts++;
        events.BarrierRaised += _ => BarrierRaises++;
        events.BarrierAbsorbed += (_, left, _) =>
        {
            BarrierAbsorbs++;
            LastBarrierLeft = left;
        };
        events.BarrierBroken += () => BarrierBreaks++;
        events.Blocked += (_, _, _, _) => Blocks++;
    }

    /// <summary>Тип перехватчика зоны получения урона («Shield», «Barrier»); пусто — перехватчика нет.</summary>
    public string GuardType(HurtboxComponent hurtbox) => hurtbox.Guard?.GetType().Name ?? "";
}
