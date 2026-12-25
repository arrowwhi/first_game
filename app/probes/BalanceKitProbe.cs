using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Godot;

namespace Game.App;

/// <summary>
/// Проба для бота-замерщика баланса (<c>checks/balance/combat_bot.gd</c>, шаг 11): готовит профиль <see cref="Session"/>
/// к заходу — новый герой, уровень и раскладка очков, надетые предметы из набора <c>checks/balance/kits.json</c>,
/// открытая и выбранная ступень. Набор пишет расчёт экономики (<c>tests/Balance/EconomyReport.cs</c>).
/// Сценарий GDScript не видит методов с типами Core, поэтому всё, что их требует, сделано здесь.
/// <para>
/// На диск ничего не пишет: <see cref="Session.NewGame"/> и правки профиля живут в памяти, сохранение — только по
/// <c>Session.Save</c>, который проба не зовёт. Путь сохранения сценарий всё равно подменяет. В игру не входит.
/// </para>
/// </summary>
public partial class BalanceKitProbe : RefCounted
{
    /// <summary>Уровень захода: ступени открываются и выбираются для него.</summary>
    private const string LevelId = "level_01";

    /// <summary>Последняя ошибка (пусто — всё прошло).</summary>
    public string Error { get; private set; } = "";

    /// <summary>
    /// Новый герой по набору <paramref name="kitName"/> из файла <paramref name="kitsPath"/> и выбранная ступень
    /// <paramref name="tier"/>. Возвращает false и пишет <see cref="Error"/>, если набор не собрался.
    /// </summary>
    public bool Apply(Session session, string kitsPath, string kitName, int tier)
    {
        try
        {
            ApplyCore(session, kitsPath, kitName, tier);
            return true;
        }
        // Набор из файла: неверный Id, место или число — ошибка проверки, а не падение сценария.
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or JsonException
            or InvalidDataException or System.Collections.Generic.KeyNotFoundException)
        {
            Error = $"{e.GetType().Name}: {e.Message}";
            GD.PushError($"BalanceKitProbe: {Error}");
            return false;
        }
    }

    /// <summary>Строка для журнала: уровень, очки, надетое.</summary>
    public string Describe(Session session)
    {
        HeroProfile p = session.Profile;
        string items = string.Join(", ", Enum.GetValues<EquipSlot>()
            .Select(s => (s, item: p.Equipment.Get(s)))
            .Where(x => x.item != null)
            .Select(x => $"{x.s}={x.item!.NamedId ?? x.item.Base.Id}/{x.item.Rarity}/L{x.item.Level}"
                + (x.item.Affixes.Count > 0 ? "[" + string.Join(" ", x.item.Affixes.Select(a => $"{a.AffixId}:{a.Value:0.###}")) + "]" : "")));
        string points = string.Join(" ", p.HeroLevel.Allocated.Where(a => a.Value > 0).Select(a => $"{a.Key}:{a.Value}"));
        return $"уровень {p.HeroLevel.Level}, очки [{points}], ступень {session.SelectedTier}, активное {p.Equipment.ActiveWeapon}; {items}";
    }

    private static void ApplyCore(Session session, string kitsPath, string kitName, int tier)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(kitsPath));
        JsonElement kit = doc.RootElement.GetProperty("kits").EnumerateArray()
            .FirstOrDefault(k => k.GetProperty("name").GetString() == kitName);
        if (kit.ValueKind != JsonValueKind.Object)
            throw new ArgumentException($"набора «{kitName}» нет в {kitsPath}");

        // Класс героя — класс базы оружия в первом месте (шаг 13): чужое для класса оружие и щит экипировка не примет.
        string weaponId = kit.GetProperty("items").EnumerateArray()
            .Where(i => i.GetProperty("slot").GetString() == nameof(EquipSlot.Weapon1))
            .Select(i => i.GetProperty("baseId").GetString()!)
            .FirstOrDefault() ?? throw new ArgumentException($"в наборе «{kitName}» нет оружия: класс героя не определить");
        if (!session.Catalog.TryGetBase(weaponId, out ItemBaseSpec? weapon))
            throw new ArgumentException($"базы «{weaponId}» набора «{kitName}» нет в справочнике");
        string heroClass = weapon.HeroClass;
        session.NewGame(heroClass);
        HeroProfile profile = session.Profile;

        // Уровень: опыт с нуля до нужного уровня одним начислением, затем раскладка очков из набора.
        int level = kit.GetProperty("heroLevel").GetInt32();
        int experience = 0;
        for (int l = 1; l < level; l++)
            experience += profile.HeroLevel.Rules.CostToNext(l);
        profile.HeroLevel.AddExperience(experience);
        foreach (JsonProperty p in kit.GetProperty("allocation").EnumerateObject())
        {
            if (!profile.HeroLevel.TryAllocate(Enum.Parse<StatId>(p.Name), p.Value.GetInt32()))
                throw new InvalidOperationException($"очки {p.Name} {p.Value} не разложились: свободных {profile.HeroLevel.UnspentPoints}");
        }

        // Надетое: стартовое снимается целиком, места заполняются по набору.
        foreach (EquipSlot slot in Enum.GetValues<EquipSlot>())
            profile.Equipment.Unequip(slot);
        foreach (JsonElement e in kit.GetProperty("items").EnumerateArray())
        {
            EquipSlot slot = Enum.Parse<EquipSlot>(e.GetProperty("slot").GetString()!);
            ItemInstance item = BuildItem(session, e);
            if (!profile.Equipment.TryEquip(item, slot, out _))
                throw new InvalidOperationException($"{item.Base.Id} не надевается в {slot}");
        }

        profile.Equipment.SetActiveWeapon(EquipSlot.Weapon1);

        // Ступень: открыть до нужной (как победы на предыдущих) и выбрать для захода.
        for (int t = profile.Tiers.HighestUnlocked(LevelId); t < tier; t++)
            profile.Tiers.MarkCleared(LevelId, t);
        if (!session.TrySelectRun(LevelId, tier))
            throw new InvalidOperationException($"ступень {tier} не выбирается");
    }

    private static ItemInstance BuildItem(Session session, JsonElement e)
    {
        int level = e.GetProperty("level").GetInt32();
        if (e.GetProperty("namedId").ValueKind == JsonValueKind.String)
        {
            string namedId = e.GetProperty("namedId").GetString()!;
            if (!session.Catalog.TryGetNamed(namedId, out NamedItemSpec? named))
                throw new ArgumentException($"именного {namedId} нет в справочнике");
            return named.Create(level);
        }

        string baseId = e.GetProperty("baseId").GetString()!;
        if (!session.Catalog.TryGetBase(baseId, out ItemBaseSpec? itemBase))
            throw new ArgumentException($"базы {baseId} нет в справочнике");
        var affixes = e.GetProperty("affixes").EnumerateArray().Select(a =>
        {
            string id = a.GetProperty("affixId").GetString()!;
            if (!session.Catalog.TryGetAffix(id, out AffixSpec? spec))
                throw new ArgumentException($"бонуса {id} нет в справочнике");
            return new AffixRoll(id, spec.Stat, spec.Kind, a.GetProperty("value").GetSingle());
        }).ToArray();
        return new ItemInstance(itemBase, level, Enum.Parse<Rarity>(e.GetProperty("rarity").GetString()!), affixes);
    }
}
