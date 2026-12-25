using System.Collections.Generic;
using System.Linq;
using Game.Abilities;
using Game.Core.Progression;
using Game.Core.Talents;
using Game.Run;
using Game.Shared;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценариев checks/session/talents.gd, checks/camp/talents_camp.gd и checks/run/run_talents.gd: деревья талантов классов из правил <see cref="Session"/> и раскладки её
/// профиля, таланты захода (<see cref="RunController.Talents"/>) и ранги, какими их видят эффекты способностей. GDScript не видит объектов Core (<c>TalentTreeSpec</c>, <c>TalentLoadout</c>), поэтому спрашивает их
/// через этот класс. Классы, ветки и узлы передаются строковыми Id.
/// Не автозагрузка и ни в одной сцене не стоит: сценарий создаёт её сам.
/// </summary>
public partial class TalentProbe : RefCounted
{
    private static TalentTreeSpec Tree(Session s, string heroClass) => s.ProfileRules.FindClass(heroClass)!.Talents!;

    private static TalentLoadout Loadout(Session s, string heroClass) => s.Profile.TalentsOf(heroClass)!;

    public string[] Classes(Session s) => s.ProfileRules.Classes.Select(c => c.Class).ToArray();

    public bool HasTree(Session s, string heroClass) => s.ProfileRules.FindClass(heroClass)?.Talents is not null;

    public int KeystonePoints(Session s, string heroClass) => Tree(s, heroClass).KeystoneBranchPoints;

    public int RunExperience(Session s, string heroClass) => Tree(s, heroClass).RunExperiencePerPoint;

    public string[] Branches(Session s, string heroClass) => Tree(s, heroClass).Branches.Select(b => b.Id).ToArray();

    /// <summary>Группа выбора ветки; пусто — ветка доступна всегда.</summary>
    public string Group(Session s, string heroClass, string branch) => Tree(s, heroClass).FindBranch(branch)!.ChoiceGroup ?? "";

    public int BranchCost(Session s, string heroClass, string branch) => Tree(s, heroClass).FindBranch(branch)!.TotalCost;

    /// <summary>Очков в видимых ветках при выбранной ветке группы (пусто — выбора нет).</summary>
    public int VisibleCost(Session s, string heroClass, string chosen) =>
        Tree(s, heroClass).AvailableBranches(chosen == "" ? null : chosen).Sum(b => b.TotalCost);

    public string[] Nodes(Session s, string heroClass, string branch) =>
        Tree(s, heroClass).FindBranch(branch)!.Nodes.Select(n => n.Id).ToArray();

    /// <summary>Узел одной строкой: «ярус ранги×цена имя=значения …».</summary>
    public string Node(Session s, string heroClass, string node)
    {
        TalentNodeSpec spec = Tree(s, heroClass).FindNode(node)!;
        IEnumerable<string> values = spec.ValueNames.Select(name => $" {name}={string.Join("/", spec.Values(name).Select(
            v => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)))}");
        return $"{spec.Tier} {spec.Ranks}x{spec.RankCost}{string.Concat(values)}";
    }

    /// <summary>
    /// Чего не хватает интерфейсу у веток и узлов класса: имени, описания, или подстановка в описании не сходится
    /// с числами узла. Пусто — всё на месте.
    /// </summary>
    public string TextProblems(Session s, string heroClass)
    {
        var problems = new List<string>();
        foreach (TalentBranchDef branch in s.FindClass(heroClass)!.Talents!.Branches)
        {
            if (branch.DisplayName == "")
                problems.Add($"{branch.Id}: нет имени");
            foreach (TalentNodeDef node in new[] { branch.Root!, branch.MiddleA!, branch.MiddleB!, branch.Keystone! })
            {
                if (node.DisplayName == "" || node.Description == "")
                    problems.Add($"{node.Id}: нет имени или описания");
                foreach (string name in node.Values.Keys)
                {
                    if (!node.Description.Contains($"{{{name}}}") && !node.Description.Contains($"{{{name}%}}"))
                        problems.Add($"{node.Id}: числа {name} нет в описании");
                }

                for (int rank = 0; rank <= node.Ranks; rank++)
                {
                    try
                    {
                        node.DescriptionText(rank);
                    }
                    catch (System.ArgumentException e)
                    {
                        problems.Add($"{node.Id}: {e.Message}");
                        break;
                    }
                }
            }
        }

        return string.Join("; ", problems);
    }

    /// <summary>Описание узла с числами; ранг 0 — все ранги.</summary>
    public string Description(Session s, string heroClass, string node, int rank) =>
        s.FindClass(heroClass)!.Talents!.Branches
            .SelectMany(b => new[] { b.Root!, b.MiddleA!, b.MiddleB!, b.Keystone! })
            .First(n => n.Id == node).DescriptionText(rank);

    public void LevelUp(Session s, int levels)
    {
        for (int i = 0; i < levels; i++)
            s.Profile.HeroLevel.AddExperience(s.Profile.HeroLevel.ExperienceToNext);
    }

    /// <summary>Покупка ранга; итог — имя <see cref="TalentRefusal"/>, «None» — куплен.</summary>
    public string Buy(Session s, string heroClass, string node) => Loadout(s, heroClass).TryBuy(node).ToString();

    public int Choose(Session s, string heroClass, string branch) => Loadout(s, heroClass).ChooseBranch(branch);

    public int Reset(Session s, string heroClass) => Loadout(s, heroClass).Reset();

    public string ChangeClass(Session s, string heroClass) => s.Profile.TryChangeClass(heroClass, s.Catalog).ToString();

    /// <summary>Раскладка одной строкой: «free=1 branch=mage_fire flame=1 heat=2», узлы по Id.</summary>
    public string Describe(Session s, string heroClass)
    {
        TalentLoadout loadout = Loadout(s, heroClass);
        return $"free={loadout.FreePoints} branch={loadout.ChosenBranch}" + string.Concat(loadout.Ranks
            .OrderBy(pair => pair.Key, System.StringComparer.Ordinal).Select(pair => $" {pair.Key}={pair.Value}"));
    }

    /// <summary>Раскладка текущего класса; пусто — у класса нет дерева.</summary>
    public string DescribeCurrent(Session s) => s.Profile.Talents is null ? "" : Describe(s, s.Profile.Class);

    /// <summary>Загрузка файла сессии, как «Продолжить» в меню.</summary>
    public bool Load(Session s) => s.Load().IsSuccess;

    public string LoadWarnings(Session s) => string.Join(",", s.LastLoadWarnings.Select(w => w.Kind));

    // ---------- Заход ----------

    /// <summary>
    /// Таланты захода одной строкой: «exp=360 free=1 branch=mage_ice frost=0+1», у узла «постоянные+временные» ранги;
    /// только узлы с временным рангом. Пусто — талантов у захода нет.
    /// </summary>
    public string DescribeRun(RunController run) => run.Talents is not { } talents
        ? ""
        : $"exp={talents.Experience} free={talents.FreePoints} branch={talents.ChosenBranch}" + string.Concat(talents.Ranks
            .OrderBy(pair => pair.Key, System.StringComparer.Ordinal)
            .Select(pair => $" {pair.Key}={talents.PermanentRank(pair.Key)}+{pair.Value}"));

    /// <summary>Итоговый ранг узла там, где его читают эффекты: через контекст способностей захода.</summary>
    public int EffectRank(RunController run, string node) => run.Abilities!.Context!.Talents!.Rank(node);

    /// <summary>Что услышали эффекты после <see cref="WatchRanks"/>: «узел=ранг» через пробел.</summary>
    public string RankLog { get; private set; } = "";

    /// <summary>Подписывается на смену рангов через контекст способностей, как подписался бы эффект узла.</summary>
    public void WatchRanks(RunController run)
    {
        RankLog = "";
        run.Abilities!.Context!.Talents!.RankChanged += (node, rank) => RankLog = $"{RankLog} {node}={rank}".Trim();
    }

    /// <summary>Эффект узла в заходе: «тип ранг», с «выкл», если не действует; пусто — эффекта у узла нет.</summary>
    public string EffectState(RunController run, string node) => run.Abilities!.GetTalentEffect(node) is not { } effect
        ? ""
        : $"{effect.GetType().Name} {effect.Rank}{(effect.IsActive ? "" : " выкл")}";

    /// <summary>Сколько взмахов насчитал «Круговой удар» к следующему круговому.</summary>
    public int SwingCount(RunController run) => ((CircularStrikeTalentEffect)run.Abilities!.GetTalentEffect("circular_strike")!).SwingCount;

    /// <summary>Узлы класса без эффекта, через запятую.</summary>
    public string NodesWithoutEffect(Session s, string heroClass) => string.Join(",",
        s.FindClass(heroClass)!.Talents!.Branches.SelectMany(b => b.Nodes).Where(n => n.Effect == null).Select(n => n.Id));
}
