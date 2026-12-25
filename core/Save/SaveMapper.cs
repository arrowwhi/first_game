using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Stats;
using Game.Core.Talents;

namespace Game.Core.Save;

/// <summary>
/// Перевод профиля героя (<see cref="HeroProfile"/>) в простые данные сохранения (<see cref="SaveData"/>) и обратно.
/// <para>
/// Восстановление терпимо к устаревшим данным: предмет с исчезнувшей базой, бонус с исчезнувшим Id, неизвестное
/// число перечисления или лишняя ступень не роняют загрузку, а дают предупреждение (<see cref="SaveWarning"/>).
/// Ошибкой (<see cref="SaveError"/>) загрузка заканчивается только без обязательных полей, с неподдерживаемой версией
/// или с заведомо неверными значениями героя: уровень меньше 1, отрицательные опыт, очки или золото, числа уровня и очков,
/// которые не помещаются в <c>int</c>.
/// </para>
/// </summary>
public static class SaveMapper
{
    /// <summary>Снимок профиля. Порядок записей устойчивый: места и характеристики по числу, уровни по Id.</summary>
    /// <exception cref="ArgumentNullException">Профиль равен <c>null</c>.</exception>
    public static SaveData Capture(HeroProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        HeroLevel hero = profile.HeroLevel;
        Equipment equipment = profile.Equipment;

        // Инициализатор объекта: свойства присваиваются сразу после конструктора, как designated initializers в C++20.
        return new SaveData
        {
            Version = SaveData.CurrentVersion,
            Hero = new HeroSave
            {
                Level = hero.Level,
                Experience = hero.Experience,
                UnspentPoints = hero.UnspentPoints,
                Allocated = hero.Allocated
                    .OrderBy(pair => pair.Key)
                    .Select(pair => new AllocatedSave { Stat = (int)pair.Key, Points = pair.Value })
                    .ToList(),
                Class = HeroClassId.IsNone(profile.Class) ? null : profile.Class,
                StartingKitsGiven = profile.StartingKitsGiven.Order(StringComparer.Ordinal).ToList<string?>(),
                Talents = CaptureTalents(profile),
            },
            Gold = profile.Wallet.Amount,
            // Ключи по порядку, чтобы одинаковый профиль давал одинаковый файл.
            Tiers = profile.Tiers.HighestByLevel
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value),
            Equipment = new EquipmentSave
            {
                Slots = Enum.GetValues<EquipSlot>()
                    .Where(slot => equipment.Get(slot) is not null)
                    .Select(slot => new EquippedSave { Slot = (int)slot, Item = CaptureItem(equipment.Get(slot)!) })
                    .ToList(),
                ActiveWeapon = (int)equipment.ActiveWeapon,
            },
            Backpack = profile.Backpack.Items.Select(CaptureItem).ToList(),
            // Профиль без магазина пишет пустой список: поле есть всегда, как у рюкзака.
            ShopStock = (profile.Shop?.Stock ?? []).Select(CaptureItem).ToList(),
            EndlessBest = profile.EndlessBest,
        };
    }

    /// <summary>
    /// Собирает профиль из сохранения. Что пропущено или поправлено, перечислено в <see cref="SaveResult{T}.Warnings"/>.
    /// <list type="bullet">
    /// <item>Нет базы предмета, неизвестная редкость, нет уровня или он меньше 1 — предмет пропущен.</item>
    /// <item>У предмета есть Id именного, а такого именного нет в справочнике — предмет пропущен
    /// (<see cref="SaveWarningKind.NamedItemMissing"/>). Есть — база и бонусы берутся из сохранения, как у обычного.</item>
    /// <item>Нет бонуса в данных или он неверен — пропущен только бонус, предмет остаётся.</item>
    /// <item>Место экипировки неизвестно, не принимает предмет или уже занято — предмет идёт в конец рюкзака.</item>
    /// <item>Рюкзак полон (вместимость уменьшили, сняли чужое оружие) — предмет всё равно ложится в рюкзак сверх
    /// вместимости с <see cref="SaveWarningKind.BackpackOverflow"/>: предметы игрока при загрузке не пропадают.</item>
    /// <item>Разложенные очки в неизвестную или неосновную характеристику — запись пропущена.</item>
    /// <item>Ступень выше последней в правилах — снижена до последней; ступень меньше 1 или пустой Id уровня — пропущены.</item>
    /// <item>Товар магазина — по тем же правилам, что предмет рюкзака. Сверх <c>ShopRules.StockSize</c> или у правил без
    /// магазина — пропущен. Нет поля <c>shopStock</c> — ассортимент пуст.</item>
    /// <item>Класс героя (с версии 2). Нет поля (версия 1) — <see cref="SaveWarningKind.ClassMissing"/>, неизвестный
    /// Id (класс удалили из данных) — <see cref="SaveWarningKind.UnknownClass"/>; в обоих случаях класс выводится из надетого: класс оружия
    /// в активном месте, затем в другом месте оружия, затем класс щита, иначе <see cref="ProfileRules.DefaultClass"/>
    /// (<see cref="InferClass"/>). Выбранному классу записан выданный стартовый набор: второй раз он не выдаётся.
    /// Разложенные очки при этом не сбрасываются.
    /// Неизвестный Id в списке выданных наборов пропускается с <see cref="SaveWarningKind.StartingKitUnknown"/>.
    /// У правил без классов класс и наборы из файла не читаются: профиль без класса.</item>
    /// <item>Оружие или щит, которые класс не принимает (лук у воина после перевода версии 1, щит у лучника), — в конец
    /// рюкзака с <see cref="SaveWarningKind.ForeignItemUnequipped"/>.</item>
    /// <item>Рекорд бесконечного режима: нет поля — 0 без предупреждения; отрицательный — 0
    /// с <see cref="SaveWarningKind.EndlessBestInvalid"/>. Рекорд не стоит того, чтобы отказать во всей загрузке.</item>
    /// <item>Таланты: нет поля — раскладки пустые без предупреждения. Класс без дерева
    /// (<see cref="SaveWarningKind.TalentClassUnknown"/>), узел или ветка не из данных (<see cref="SaveWarningKind.TalentMissing"/>)
    /// пропускаются; раскладка, которую правила не пускают, приводится к допустимой (<see cref="TalentLoadout.Restore"/>,
    /// <see cref="SaveWarningKind.TalentInvalid"/>). Снятые очки остаются свободными.
    /// У правил без классов поле не читается.</item>
    /// </list>
    /// Опыт сверх стоимости уровня не ошибка: он поднимает уровень так же, как начисление в игре.
    /// Сначала раскладывается рюкзак, затем экипировка: предметы, не вставшие на место, оказываются после рюкзачных.
    /// </summary>
    /// <exception cref="ArgumentNullException">Один из аргументов равен <c>null</c>.</exception>
    public static SaveResult<HeroProfile> Restore(SaveData data, ProfileRules rules, IItemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(catalog);

        if (data.FindMissingRequired() is { } missing)
            return SaveResult<HeroProfile>.Failure(SaveError.MissingField, $"Нет обязательного поля {missing}.");

        // После FindMissingRequired обязательные поля не null; ! и .Value снимают предупреждения компилятора.
        int version = data.Version!.Value;
        if (version > SaveData.CurrentVersion)
            return SaveResult<HeroProfile>.Failure(
                SaveError.UnsupportedVersion,
                $"Версия сохранения {version} новее поддерживаемой {SaveData.CurrentVersion}.");
        if (version < 1)
            return SaveResult<HeroProfile>.Failure(SaveError.Corrupted, $"Версия {version} меньше 1.");

        HeroSave heroSave = data.Hero!;
        int level = heroSave.Level!.Value;
        int experience = heroSave.Experience!.Value;
        int unspent = heroSave.UnspentPoints!.Value;
        int gold = data.Gold!.Value;
        if (level < 1)
            return Corrupted($"Уровень героя {level} меньше 1.");
        if (experience < 0)
            return Corrupted($"Опыт героя {experience} отрицательный.");
        if (unspent < 0)
            return Corrupted($"Свободных очков {unspent}, меньше нуля.");
        if (gold < 0)
            return Corrupted($"Золота {gold}, меньше нуля.");

        var warnings = new List<SaveWarning>();

        Dictionary<StatId, int>? allocated = RestoreAllocated(heroSave.Allocated, warnings, out string? allocatedError);
        if (allocated is null)
            return Corrupted(allocatedError!);

        HeroLevel heroLevel;
        try
        {
            // Лишний опыт (например, после удешевления уровней) FromState сам проводит через повышение уровня.
            heroLevel = HeroLevel.FromState(rules.Levels, level, experience, unspent, allocated);
        }
        // Явные проверки выше отсеивают очевидно неверные числа, но не все: на огромном уровне петля повышения
        // переполняет уровень, стоимость или очки, и FromState отвечает OverflowException или
        // ArgumentOutOfRangeException (наследник ArgumentException). Такие числа игра записать не могла.
        // when — фильтр исключения: catch срабатывает, только если условие истинно; в C++ такого нет.
        catch (Exception e) when (e is ArgumentException or OverflowException)
        {
            return Corrupted($"Уровень {level}, опыт {experience} или очки {unspent} не восстанавливаются: {e.Message}");
        }

        // Все очки вместе должны помещаться в int: иначе ResetAllocation, вернув разложенные очки в свободные,
        // бросит OverflowException уже в игре. Считаем в long, чтобы сумма сама не переполнилась.
        long totalPoints = heroLevel.UnspentPoints + heroLevel.Allocated.Values.Sum(points => (long)points);
        if (totalPoints > int.MaxValue)
            return Corrupted($"Всего очков {totalPoints}: свободные вместе с разложенными не помещаются в int.");

        DifficultyTiers tiers = new(rules.Difficulty, RestoreTiers(data.Tiers, rules.Difficulty, warnings));
        List<ItemInstance> shopStock = RestoreShopStock(data.ShopStock, rules, catalog, warnings);
        string heroClass = RestoreClass(heroSave, data.Equipment, rules, catalog, warnings, out HashSet<string> kitsGiven);
        int endlessBest = RestoreEndlessBest(data.EndlessBest, warnings);
        var profile = new HeroProfile(rules, heroLevel, new Wallet(gold), tiers, shopStock, heroClass, kitsGiven, endlessBest);

        // IReadOnlyList<T> ковариантен: список ItemSave читается как список ItemSave?, элемент в JSON может быть null.
        IReadOnlyList<ItemSave?> backpack = data.Backpack ?? [];
        for (int i = 0; i < backpack.Count; i++)
        {
            string where = $"рюкзак, ячейка {i}";
            if (RestoreItem(backpack[i], where, catalog, warnings) is { } item)
                AddToBackpack(profile.Backpack, item, where, warnings);
        }

        RestoreEquipment(data.Equipment, profile, catalog, warnings);
        if (rules.HasClasses)
            RestoreTalents(heroSave.Talents, profile, warnings);

        return SaveResult<HeroProfile>.Success(profile, warnings);
    }

    // Нет поля (файл до бесконечного режима) — 0 молча; отрицательное — 0 с предупреждением, как неверная ступень.
    private static int RestoreEndlessBest(int? saved, List<SaveWarning> warnings)
    {
        if (saved is not { } best)
            return 0;
        if (best >= 0)
            return best;

        warnings.Add(new SaveWarning(SaveWarningKind.EndlessBestInvalid, $"Рекорд бесконечного режима {best} меньше нуля: взят 0."));
        return 0;
    }

    // Классы и узлы по порядку Id, чтобы одинаковый профиль давал одинаковый файл; пустые раскладки не пишутся.
    private static Dictionary<string, TalentsSave?> CaptureTalents(HeroProfile profile)
    {
        var saved = new Dictionary<string, TalentsSave?>();
        foreach (string heroClass in profile.Rules.Classes.Select(spec => spec.Class).Order(StringComparer.Ordinal))
        {
            if (profile.TalentsOf(heroClass) is not { IsEmpty: false } talents)
                continue;
            saved[heroClass] = new TalentsSave
            {
                Branch = talents.ChosenBranch,
                Ranks = talents.Ranks
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .ToDictionary(pair => pair.Key, pair => (int?)pair.Value),
            };
        }

        return saved;
    }

    private static void RestoreTalents(Dictionary<string, TalentsSave?>? saved, HeroProfile profile, List<SaveWarning> warnings)
    {
        foreach ((string heroClass, TalentsSave? entry) in saved ?? new Dictionary<string, TalentsSave?>())
        {
            if (profile.TalentsOf(heroClass) is not { } talents)
            {
                warnings.Add(new SaveWarning(
                    SaveWarningKind.TalentClassUnknown,
                    $"Таланты класса «{heroClass}»: такого класса или его дерева нет в правилах, раскладка пропущена."));
                continue;
            }

            string? branch = entry?.Branch;
            if (branch is not null && talents.Tree.FindBranch(branch)?.ChoiceGroup is null)
            {
                warnings.Add(new SaveWarning(
                    SaveWarningKind.TalentMissing,
                    $"Таланты класса {heroClass}: ветки на выбор «{branch}» нет в дереве, выбор снят."));
                branch = null;
            }

            var ranks = new Dictionary<string, int>();
            foreach ((string nodeId, int? rank) in entry?.Ranks ?? new Dictionary<string, int?>())
            {
                if (talents.Tree.FindNode(nodeId) is null)
                    warnings.Add(new SaveWarning(
                        SaveWarningKind.TalentMissing,
                        $"Таланты класса {heroClass}: узла «{nodeId}» нет в дереве, очки возвращены."));
                else if (rank is not { } value || value < 1)
                    warnings.Add(new SaveWarning(
                        SaveWarningKind.TalentInvalid,
                        $"Таланты класса {heroClass}: у узла {nodeId} нет ранга или он меньше 1, запись пропущена."));
                else
                    ranks[nodeId] = value;
            }

            foreach ((string nodeId, int lost) in talents.Restore(branch, ranks))
                warnings.Add(new SaveWarning(
                    SaveWarningKind.TalentInvalid,
                    $"Таланты класса {heroClass}: узел {nodeId}, снято рангов {lost} — правила дерева или очки уровня их не допускают."));
        }
    }

    private static SaveResult<HeroProfile> Corrupted(string message) =>
        SaveResult<HeroProfile>.Failure(SaveError.Corrupted, message);

    private static ItemSave CaptureItem(ItemInstance item) => new()
    {
        BaseId = item.Base.Id,
        Level = item.Level,
        Rarity = (int)item.Rarity,
        Affixes = item.Affixes
            .Select(affix => new AffixSave { AffixId = affix.AffixId, Value = affix.Value })
            .ToList(),
        NamedId = item.NamedId,
    };

    // null — значения повреждены (отрицательные очки), текст в error. Неизвестные записи пропускаются с предупреждением.
    private static Dictionary<StatId, int>? RestoreAllocated(
        IReadOnlyList<AllocatedSave?>? entries,
        List<SaveWarning> warnings,
        out string? error)
    {
        error = null;
        var allocated = new Dictionary<StatId, int>();
        foreach (AllocatedSave? entry in entries ?? [])
        {
            if (entry?.Stat is not { } number || entry.Points is not { } points)
            {
                warnings.Add(new SaveWarning(SaveWarningKind.StatUnknown, "Запись разложенных очков без характеристики или без очков: пропущена."));
                continue;
            }

            // Число приводится к перечислению без проверки, как static_cast в C++; поэтому IsDefined.
            var stat = (StatId)number;
            if (!Enum.IsDefined(stat) || !stat.IsPrimary())
            {
                warnings.Add(new SaveWarning(SaveWarningKind.StatUnknown, $"Очки в характеристику {number}: это не основная характеристика, запись пропущена."));
                continue;
            }

            if (points < 0)
            {
                error = $"Очков в {stat} {points}, меньше нуля.";
                return null;
            }

            if (!allocated.TryAdd(stat, points))
                warnings.Add(new SaveWarning(SaveWarningKind.StatUnknown, $"Очки в {stat} записаны повторно: взята первая запись."));
        }

        return allocated;
    }

    // Класс героя и выданные наборы. У правил без классов — None и пустой набор, поля файла не читаются.
    private static string RestoreClass(
        HeroSave heroSave,
        EquipmentSave? equipment,
        ProfileRules rules,
        IItemCatalog catalog,
        List<SaveWarning> warnings,
        out HashSet<string> kitsGiven)
    {
        kitsGiven = new HashSet<string>();
        if (!rules.HasClasses)
            return HeroClassId.None;

        foreach (string? id in heroSave.StartingKitsGiven ?? [])
        {
            if (id is null || rules.FindClass(id) is null)
            {
                warnings.Add(new SaveWarning(
                    SaveWarningKind.StartingKitUnknown,
                    $"Стартовый набор выдан классу «{id}», а такого класса нет: запись пропущена."));
                continue;
            }

            kitsGiven.Add(id);
        }

        // Без класса в файле (версия 1) или с неизвестным классом класс выводится из надетого: игрок, который бегал
        // с посохом, остаётся магом и не теряет оружие в руках. Набор выбранного класса считается выданным: до классов
        // герой начинал с оружием, а при порче файла второй бесплатный набор не нужен.
        if (heroSave.Class is not { } heroClass)
        {
            (string inferred, string source) = InferClass(equipment, rules, catalog);
            warnings.Add(new SaveWarning(
                SaveWarningKind.ClassMissing,
                $"Класс героя не записан (сохранение до классов): взят класс {inferred} ({source})."));
            kitsGiven.Add(inferred);
            return inferred;
        }

        // Класс удалили из данных (или файл правили руками): не повреждение, герой продолжает другим классом.
        if (rules.FindClass(heroClass) is null)
        {
            (string inferred, string source) = InferClass(equipment, rules, catalog);
            warnings.Add(new SaveWarning(
                SaveWarningKind.UnknownClass,
                $"Класса героя «{heroClass}» нет в правилах: взят класс {inferred} ({source})."));
            kitsGiven.Add(inferred);
            return inferred;
        }

        return heroClass;
    }

    /// <summary>
    /// Класс героя по надетому, когда в файле его нет или он неизвестен: класс оружия в активном месте
    /// (<c>activeWeapon</c>; не место оружия или нет поля — <see cref="EquipSlot.Weapon1"/>), если место пусто или
    /// предмет не опознан (загрузка его не восстановит: нет базы, неверный уровень или редкость, исчезнувший именной;
    /// у базы нет класса из правил) — в другом месте оружия, затем класс
    /// щита, иначе <see cref="ProfileRules.DefaultClass"/>. Возвращает класс и откуда он взят (для текста предупреждения).
    /// </summary>
    private static (string Class, string Source) InferClass(EquipmentSave? equipment, ProfileRules rules, IItemCatalog catalog)
    {
        var active = equipment?.ActiveWeapon is { } number && Enum.IsDefined((EquipSlot)number) && ((EquipSlot)number).IsWeapon()
            ? (EquipSlot)number
            : EquipSlot.Weapon1;
        EquipSlot other = active == EquipSlot.Weapon1 ? EquipSlot.Weapon2 : EquipSlot.Weapon1;

        foreach ((EquipSlot slot, string source) in new[]
                 {
                     (active, "по оружию в руках"),
                     (other, "по второму оружию"),
                     (EquipSlot.Shield, "по щиту"),
                 })
        {
            if (ClassOfSlot(equipment, slot, rules, catalog) is { } found)
                return (found, source);
        }

        return (rules.DefaultClass, "класс по умолчанию: оружия и щита нет");
    }

    // Класс предмета, который загрузка поставит на это место: первая запись места, чей предмет восстанавливается
    // (RestoreEquipment ставит на место первый восстановленный, следующие уходят в рюкзак). Опознан ли предмет,
    // решает тот же RestoreItem, что и при загрузке (уровень, редкость, именной, база); его предупреждения здесь
    // выбрасываются, загрузка запишет их сама. null — такого предмета нет или у него нет класса из правил.
    private static string? ClassOfSlot(EquipmentSave? equipment, EquipSlot slot, ProfileRules rules, IItemCatalog catalog)
    {
        foreach (EquippedSave? entry in equipment?.Slots ?? [])
        {
            if (entry?.Slot != (int)slot || RestoreItem(entry.Item, "", catalog, []) is not { } item)
                continue;
            if (!slot.Accepts(item.Slot) || item.HeroClass == HeroClassId.None || rules.FindClass(item.HeroClass) is null)
                return null;
            return item.HeroClass;
        }

        return null;
    }

    private static Dictionary<string, int> RestoreTiers(
        Dictionary<string, int>? saved,
        DifficultyRules rules,
        List<SaveWarning> warnings)
    {
        var tiers = new Dictionary<string, int>();
        foreach ((string levelId, int tier) in saved ?? new Dictionary<string, int>())
        {
            if (string.IsNullOrWhiteSpace(levelId))
            {
                warnings.Add(new SaveWarning(SaveWarningKind.TierInvalid, $"Ступень {tier} без Id уровня: пропущена."));
                continue;
            }

            if (tier < 1)
            {
                warnings.Add(new SaveWarning(SaveWarningKind.TierInvalid, $"Ступень {tier} уровня {levelId} меньше 1: пропущена."));
                continue;
            }

            // Конструктор DifficultyTiers обрезал бы ступень и сам, но молча; здесь обрезаем, чтобы записать предупреждение.
            if (tier > rules.MaxTier)
            {
                warnings.Add(new SaveWarning(
                    SaveWarningKind.TierClamped,
                    $"Ступень {tier} уровня {levelId} выше последней {rules.MaxTier}: снижена до {rules.MaxTier}."));
                tiers[levelId] = rules.MaxTier;
                continue;
            }

            tiers[levelId] = tier;
        }

        return tiers;
    }

    private static void RestoreEquipment(
        EquipmentSave? saved,
        HeroProfile profile,
        IItemCatalog catalog,
        List<SaveWarning> warnings)
    {
        Equipment equipment = profile.Equipment;
        IReadOnlyList<EquippedSave?> slots = saved?.Slots ?? [];
        for (int i = 0; i < slots.Count; i++)
        {
            EquippedSave? entry = slots[i];
            string where = entry?.Slot is { } number ? $"экипировка, место {number}" : $"экипировка, запись {i}";
            if (RestoreItem(entry?.Item, where, catalog, warnings) is not { } item)
                continue;

            // Чужое оружие или щит не теряются: в рюкзак, при нехватке места — сверх вместимости.
            if (Equipment.ClassRefusal(item, equipment.Class, equipment.HasShieldSlot) != EquipRefusal.None)
            {
                warnings.Add(new SaveWarning(
                    SaveWarningKind.ForeignItemUnequipped,
                    $"Предмет {item.Base.Id} ({where}): класс {equipment.Class} его не принимает, предмет отправлен в рюкзак."));
                AddToBackpack(profile.Backpack, item, where, warnings);
                continue;
            }

            var slot = (EquipSlot)(entry!.Slot ?? 0);
            if (!Enum.IsDefined(slot))
            {
                warnings.Add(new SaveWarning(
                    SaveWarningKind.EquipSlotUnknown,
                    $"Предмет {item.Base.Id} ({where}): неизвестное место, предмет отправлен в рюкзак."));
                AddToBackpack(profile.Backpack, item, where, warnings);
                continue;
            }

            // TryEquip заменил бы прежний предмет, поэтому занятость проверяется отдельно.
            if (equipment.Get(slot) is not null || !equipment.TryEquip(item, slot, out _))
            {
                warnings.Add(new SaveWarning(
                    SaveWarningKind.EquipSlotRejected,
                    $"Предмет {item.Base.Id} ({where}): место {slot} занято или не принимает {item.Slot}, предмет отправлен в рюкзак."));
                AddToBackpack(profile.Backpack, item, where, warnings);
            }
        }

        RestoreActiveWeapon(saved?.ActiveWeapon, equipment, warnings);

        // Руки не остаются пустыми, если во втором месте есть оружие: активное место пусто, потому что чужое оружие
        // ушло в рюкзак, или потому что так записано (старое сохранение, где оружие было только во втором месте).
        // В игре герой сам берёт второе оружие, когда в активном месте пусто (Hero.SetWeaponInSlot).
        EquipSlot other = equipment.ActiveWeapon == EquipSlot.Weapon1 ? EquipSlot.Weapon2 : EquipSlot.Weapon1;
        if (equipment.ActiveWeaponItem is null && equipment.Get(other) is not null)
            equipment.SetActiveWeapon(other);
    }

    private static void RestoreActiveWeapon(int? saved, Equipment equipment, List<SaveWarning> warnings)
    {
        if (saved is not { } activeNumber)
            return;

        var active = (EquipSlot)activeNumber;
        if (Enum.IsDefined(active) && active.IsWeapon())
        {
            equipment.SetActiveWeapon(active);
            return;
        }

        warnings.Add(new SaveWarning(
            SaveWarningKind.ActiveWeaponInvalid,
            $"Активное оружие {activeNumber} — не место для оружия: взято {EquipSlot.Weapon1}."));
    }

    // Товары по порядку; устаревшие пропускаются, как предметы рюкзака. Магазин принимает не больше StockSize.
    private static List<ItemInstance> RestoreShopStock(
        IReadOnlyList<ItemSave?>? saved,
        ProfileRules rules,
        IItemCatalog catalog,
        List<SaveWarning> warnings)
    {
        var stock = new List<ItemInstance>();
        IReadOnlyList<ItemSave?> entries = saved ?? [];
        int capacity = rules.Shop?.StockSize ?? 0;
        for (int i = 0; i < entries.Count; i++)
        {
            string where = $"магазин, товар {i}";
            if (RestoreItem(entries[i], where, catalog, warnings) is not { } item)
                continue;

            if (stock.Count >= capacity)
            {
                warnings.Add(new SaveWarning(
                    SaveWarningKind.ShopStockDropped,
                    rules.HasShop
                        ? $"Товар {item.Base.Id} ({where}): в ассортименте уже {capacity}, больше не помещается, пропущен."
                        : $"Товар {item.Base.Id} ({where}): у правил профиля нет магазина, пропущен."));
                continue;
            }

            stock.Add(item);
        }

        return stock;
    }

    // Кладёт предмет в рюкзак; полный рюкзак не отказывает: предмет ложится сверх вместимости (Backpack.AddOverflow),
    // чтобы предмет игрока не пропал (вместимость уменьшили, чужое оружие сняли при переводе версии 1).
    private static void AddToBackpack(Backpack backpack, ItemInstance item, string where, List<SaveWarning> warnings)
    {
        if (backpack.TryAdd(item))
            return;

        backpack.AddOverflow(item);
        warnings.Add(new SaveWarning(
            SaveWarningKind.BackpackOverflow,
            $"Предмет {item.Base.Id} ({where}) лёг в рюкзак сверх вместимости: {backpack.Count} из {backpack.Capacity}."));
    }

    // null — предмет пропущен, причина записана в warnings.
    private static ItemInstance? RestoreItem(
        ItemSave? saved,
        string where,
        IItemCatalog catalog,
        List<SaveWarning> warnings)
    {
        if (saved is null || string.IsNullOrWhiteSpace(saved.BaseId) || saved.Level is not { } level || saved.Rarity is not { } rarityNumber)
        {
            warnings.Add(new SaveWarning(SaveWarningKind.ItemInvalid, $"Предмет ({where}) без базы, уровня или редкости: пропущен."));
            return null;
        }

        string baseId = saved.BaseId;
        if (level < 1)
        {
            warnings.Add(new SaveWarning(SaveWarningKind.ItemInvalid, $"Предмет {baseId} ({where}) уровня {level}, меньше 1: пропущен."));
            return null;
        }

        var rarity = (Rarity)rarityNumber;
        if (!Enum.IsDefined(rarity))
        {
            warnings.Add(new SaveWarning(SaveWarningKind.RarityUnknown, $"Предмет {baseId} ({where}): неизвестная редкость {rarityNumber}, пропущен."));
            return null;
        }

        // Именной, которого больше нет в данных, пропускается целиком: без признака он стал бы обычным предметом
        // с чужими бонусами. Сам NamedItemSpec дальше не нужен: числа берутся из сохранения, как у обычного.
        string? namedId = saved.NamedId;
        if (namedId is not null && (string.IsNullOrWhiteSpace(namedId) || !catalog.TryGetNamed(namedId, out _)))
        {
            warnings.Add(new SaveWarning(SaveWarningKind.NamedItemMissing, $"Предмет {baseId} ({where}): именного «{namedId}» нет в данных, пропущен."));
            return null;
        }

        if (!catalog.TryGetBase(baseId, out ItemBaseSpec? itemBase))
        {
            warnings.Add(new SaveWarning(SaveWarningKind.ItemBaseMissing, $"Предмет {baseId} ({where}): такой базы нет в данных, пропущен."));
            return null;
        }

        var affixes = new List<AffixRoll>();
        var seen = new HashSet<string>();
        foreach (AffixSave? affix in saved.Affixes ?? [])
        {
            if (affix is null || string.IsNullOrWhiteSpace(affix.AffixId) || affix.Value is not { } value || !float.IsFinite(value))
            {
                warnings.Add(new SaveWarning(SaveWarningKind.AffixInvalid, $"Бонус предмета {baseId} ({where}) без Id или без конечного значения: пропущен."));
                continue;
            }

            string affixId = affix.AffixId;
            if (!seen.Add(affixId))
            {
                warnings.Add(new SaveWarning(SaveWarningKind.AffixInvalid, $"Бонус {affixId} предмета {baseId} ({where}) повторяется: пропущен."));
                continue;
            }

            if (!catalog.TryGetAffix(affixId, out AffixSpec? spec))
            {
                warnings.Add(new SaveWarning(SaveWarningKind.AffixMissing, $"Бонус {affixId} предмета {baseId} ({where}): такого бонуса нет в данных, пропущен."));
                continue;
            }

            affixes.Add(new AffixRoll(affixId, spec.Stat, spec.Kind, value));
        }

        return new ItemInstance(itemBase, level, rarity, affixes, namedId);
    }
}
