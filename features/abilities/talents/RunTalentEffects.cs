using System.Collections.Generic;
using System.Linq;
using Game.Core.Talents;
using Game.Shared;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Эффекты узлов дерева талантов одного захода. Создаёт эффект каждому узлу, у которого он задан в данных, и отдаёт
/// ранги: при подключении — нынешние (купленные в лагере), дальше — по <see cref="RunTalents.RankChanged"/>.
/// Обычный объект C#; владеет им <see cref="RunAbilitiesController"/>.
/// </summary>
/// <remarks>
/// Эффекты создаются сразу всем узлам, а не только взятым: узел может менять числа другого
/// (<see cref="NodeValueTalentEffect"/>), и порядок покупок тогда не важен.
/// </remarks>
public sealed class RunTalentEffects
{
    private readonly RunTalents _talents;
    private readonly Dictionary<string, TalentEffect> _effects = new();
    private bool _attached;

    public RunTalentEffects(TalentTreeDef tree, RunTalents talents, AbilityContext context)
    {
        _talents = talents;
        foreach (TalentNodeDef node in tree.Branches.Where(branch => branch != null).SelectMany(branch => branch.Nodes))
        {
            // Узел без эффекта — не ошибка: у части классов эффектов ещё нет.
            if (node.Effect is not RunTalentEffectDef def || talents.Tree.FindNode(node.Id) is not { } spec)
                continue;
            if (def.RequiredValues.FirstOrDefault(name => !spec.HasValue(name)) is { } missing)
            {
                GD.PushError($"Талант {node.Id}: эффекту {def.GetType().Name} нужно число «{missing}», его нет в Values. Узел не действует.");
                continue;
            }

            TalentEffect effect = def.CreateEffect();
            effect.Bind(context, spec);
            _effects[node.Id] = effect;
        }
    }

    /// <summary>Эффект узла по Id, взят он или нет; null — эффекта нет.</summary>
    public TalentEffect? Find(string nodeId) => _effects.GetValueOrDefault(nodeId);

    /// <summary>Включить эффекты взятых узлов и следить за рангами.</summary>
    public void Attach()
    {
        if (_attached)
            return;
        _attached = true;
        _talents.RankChanged += OnRankChanged;
        foreach ((string id, TalentEffect effect) in _effects)
        {
            effect.SetRank(_talents.Rank(id));
            effect.Attach();
        }
    }

    /// <summary>Выключить все эффекты: снять подписки и модификаторы.</summary>
    public void Detach()
    {
        if (!_attached)
            return;
        _attached = false;
        _talents.RankChanged -= OnRankChanged;
        foreach (TalentEffect effect in _effects.Values)
            effect.Detach();
    }

    public void Tick(float dt)
    {
        foreach (TalentEffect effect in _effects.Values)
            effect.Tick(dt);
    }

    private void OnRankChanged(string nodeId, int rank) => Find(nodeId)?.SetRank(rank);
}
