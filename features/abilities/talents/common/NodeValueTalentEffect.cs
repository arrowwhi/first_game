using Godot;

namespace Game.Abilities;

/// <summary>
/// Меняет число другого узла (<see cref="NodeValueTalentDef"/>), пока взят этот. Сам узел-цель может быть ещё не взят:
/// число просто ждёт его.
/// </summary>
public sealed class NodeValueTalentEffect : TalentEffect
{
    private readonly NodeValueTalentDef _def;

    public NodeValueTalentEffect(NodeValueTalentDef def)
    {
        _def = def;
    }

    protected override void OnEnabled() => Apply();

    protected override void OnNumbersChanged() => Apply();

    protected override void OnDisabled()
    {
        if (Context.FindTalent(_def.TargetNode) is not { } target)
            return;
        target.Values.Remove(this);
        target.NotifyValuesChanged();
    }

    private void Apply()
    {
        if (Context.FindTalent(_def.TargetNode) is not { } target || !target.Values.Node.HasValue(_def.TargetValue))
        {
            GD.PushError($"Талант {Values.Node.Id}: у узла «{_def.TargetNode}» нет эффекта или числа «{_def.TargetValue}», менять нечего.");
            return;
        }

        target.Values.Set(this, _def.TargetValue, _def.Change, Value(_def.ValueName));
        target.NotifyValuesChanged();
    }
}
