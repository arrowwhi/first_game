using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Abilities;
using Game.Core.Abilities;
using Game.Core.Combat;
using Game.Core.Items;
using Game.Core.Save;
using Game.Enemies;
using Game.Items;
using Game.Run;
using Game.Shared;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Модель админки данных (<see cref="DataAdminScreen"/>): копии файлов данных (<see cref="AdminGraph"/>), списки
/// вкладок, правка, отмена, запись, создание копии и пометки о месте ресурса в игре. Обычный объект C#, как объекты
/// Core: экран зовёт его методы и по событию <see cref="Changed"/> перерисовывает виджеты.
/// <para>
/// Списки — те же явные ресурсы-списки, что у игры (CLAUDE.md, «Данные», правило 5): предметы — базы, бонусы
/// наборов и бонусы именных, именные из <c>item_database.tres</c>; способности — <c>ability_pool.tres</c>; классы героя — <c>Classes</c> из <c>profile_rules.tres</c>.
/// У врагов списка нет: они берутся из папки <c>data/enemies/</c>, как в проверке полноты карты добычи
/// (<see cref="ItemDataCheck"/>), а в каких волнах враг стоит — из уровня (<see cref="BalanceSnapshot.WaveEnemies"/>).
/// </para>
/// <para>
/// Запись (<see cref="Save"/>): проверка всего графа (<see cref="AdminValidator"/>) → <see cref="ResourceSaver"/>
/// в тот же файл → у врагов и способностей обновление закешированного экземпляра (<c>CacheMode.Replace</c>: новые
/// числа попадают в тот же объект, который держат сцены и списки игры; предметы и классы — после перезапуска, см.
/// <see cref="RefreshesCache"/>) → перезапись снимка баланса (<see cref="BalanceSnapshot"/>).
/// </para>
/// </summary>
public sealed class AdminData
{
    public const string AbilityPoolPath = "res://data/abilities/ability_pool.tres";
    public const string EnemiesDir = "res://data/enemies";

    /// <summary>Названия фильтра вида на вкладках; пункт 0 — «все».</summary>
    public static readonly string[] ItemKinds = ["Все", "Базы", "Бонусы", "Именные"];
    public static readonly string[] AbilityKinds = ["Все", "Применяемые", "Пассивные", "Способности оружия", "Усиления"];
    public static readonly string[] ClassKinds = ["Все", "Со щитом", "Без щита"];

    private readonly AdminValidator _validator = new();
    private readonly List<AdminEntry> _entries = new();
    private readonly Dictionary<string, PackedScene> _enemyScenes = new();
    private readonly HashSet<string> _enemiesInWaves = new();
    private AdminGraph _graph = new();

    /// <summary>Что-то в данных админки изменилось: правка, отмена, запись, новая копия.</summary>
    public event Action<AdminEntry>? Changed;

    public ItemDatabaseDef Database { get; private set; } = null!;
    public AbilityPoolDef Pool { get; private set; } = null!;
    public LootTableMapDef LootMap { get; private set; } = null!;
    public ProfileRulesDef ProfileRules { get; private set; } = null!;

    /// <summary>Виды врагов для фильтра: по классу ресурса, в порядке первого появления; пункт 0 — «все».</summary>
    public List<string> EnemyKinds { get; } = ["Все"];

    /// <summary>
    /// Можно ли писать файлы: игра запущена из проекта (сборка редактора, папка <c>res://data</c> лежит на диске).
    /// В собранном приложении <c>res://</c> — архив pck, писать туда нельзя.
    /// </summary>
    public bool CanWrite { get; private set; }

    /// <summary>Почему писать нельзя; пусто — можно.</summary>
    public string WriteBlockedReason { get; private set; } = "";

    /// <summary>Чем кончилась последняя перезапись снимка баланса; пусто — удалась или не было.</summary>
    public string SnapshotProblem { get; private set; } = "";

    public IReadOnlyList<AdminEntry> All => _entries;

    public IEnumerable<AdminEntry> EntriesOf(AdminTab tab) => _entries.Where(e => e.Tab == tab);

    public AdminEntry? Find(AdminTab tab, string id) => _entries.FirstOrDefault(e => e.Tab == tab && e.Id == id);

    public bool HasUnsaved => _entries.Any(e => e.Dirty);

    /// <summary>Почему нельзя создать копию, пока есть несохранённые правки.</summary>
    public const string UnsavedCopyHint = "Есть несохранённые правки: сначала сохраните или отмените правки.";

    /// <summary>Грузит копии данных с диска и строит списки вкладок. Прежние копии и правки отбрасываются.</summary>
    public void Load()
    {
        CanWrite = OS.HasFeature("editor")
                   && File.Exists(ProjectSettings.GlobalizePath("res://project.godot"))
                   && Directory.Exists(ProjectSettings.GlobalizePath(AdminGraph.DataRoot));
        WriteBlockedReason = CanWrite
            ? ""
            : "Запись в файлы данных работает только при запуске игры из проекта (godot-mono --path . или редактор): "
              + "в собранном приложении данные лежат в архиве.";

        _graph = new AdminGraph();
        _entries.Clear();
        Database = LoadAs<ItemDatabaseDef>(BalanceSnapshot.ItemDatabasePath);
        Pool = LoadAs<AbilityPoolDef>(AbilityPoolPath);
        LootMap = LoadAs<LootTableMapDef>(BalanceSnapshot.LootMapPath);
        ProfileRules = LoadAs<ProfileRulesDef>(BalanceSnapshot.ProfileRulesPath);

        foreach (ItemBaseDef def in Database.Bases.Where(d => d != null))
            AddItem(def);
        foreach (AffixDef def in AllAffixes())
            AddItem(def);
        foreach (NamedItemDef def in Database.NamedItems.Where(d => d != null))
            AddItem(def);
        foreach (AbilityDef def in Pool.Abilities.Where(d => d != null))
            AddAbility(def);

        // Волны уровня — из кеша ресурсов: админка их не правит, ей нужны только сцены и Id врагов.
        _enemyScenes.Clear();
        _enemiesInWaves.Clear();
        foreach ((EnemyDef def, PackedScene scene) in BalanceSnapshot.WaveEnemies(GD.Load<LevelDef>(BalanceSnapshot.LevelPath)))
        {
            _enemiesInWaves.Add(def.Id);
            _enemyScenes.TryAdd(def.Id, scene);
        }

        foreach (string file in DirAccess.GetFilesAt(EnemiesDir).Order(StringComparer.Ordinal))
        {
            if (file.GetExtension() == "tres" && _graph.Load(EnemiesDir.PathJoin(file)) is EnemyDef enemy)
                AddEnemy(enemy);
        }

        foreach (HeroClassDef def in ProfileRules.Classes.Where(d => d != null))
            AddClass(def);

        foreach (AdminEntry entry in _entries)
            RefreshNotes(entry);
    }

    // ---------- Правка и отмена ----------

    /// <summary>Записывает значение строки карточки в копию ресурса и отмечает его изменённым.</summary>
    public void SetValue(AdminEntry entry, AdminField field, Variant value)
    {
        if (!field.Editable)
            throw new InvalidOperationException($"Строка «{field.Label}» не правится.");
        AdminFields.Apply(field, value);
        entry.Dirty = true;
        RefreshNotesAfter(entry);
        Changed?.Invoke(entry);
    }

    /// <summary>Возвращает копии значения из файла: с диска читается свежая копия, значения переносятся в старую.</summary>
    public void Revert(AdminEntry entry)
    {
        Resource? disk = ResourceLoader.Load(entry.Path, "", ResourceLoader.CacheMode.Ignore);
        if (disk == null)
            throw new InvalidOperationException($"{entry.Path} не загрузился.");
        AdminFields.CopyValues(disk, entry.Resource);
        entry.Dirty = false;
        RefreshNotesAfter(entry);
        Changed?.Invoke(entry);
    }

    // ---------- Запись ----------

    /// <summary>
    /// Проверяет и записывает ресурсы (обычно — все изменённые). Проверка идёт по всему графу с правками:
    /// это и есть данные после записи. Невалидное не пишется. Пустой список ошибок — записано.
    /// <para>
    /// Запись в два шага, чтобы не оставить на диске половину правки. Сначала готовятся тексты всех файлов
    /// (<see cref="Prepare"/>: запись движка, склейка с прежним текстом, чтение с диска); если хоть один не готов,
    /// не пишется ни один. Потом готовые тексты пишутся подряд. Если запись всё же сорвалась на середине
    /// (диск, права), ошибка называет, что записано, а что нет, а снимок баланса строится по тому, что на диске.
    /// </para>
    /// </summary>
    public List<string> Save(IReadOnlyCollection<AdminEntry> entries)
    {
        if (!CanWrite)
            return [WriteBlockedReason];
        if (entries.Count == 0)
            return [];

        ulong started = Time.GetTicksMsec();
        List<string> errors = _validator.Validate(this, entries.Select(e => e.Resource),
            itemsChanged: entries.Any(e => e.Tab is AdminTab.Items or AdminTab.Classes),
            abilitiesChanged: entries.Any(e => e.Tab == AdminTab.Abilities));
        if (errors.Count > 0)
            return errors;

        var texts = new List<(AdminEntry Entry, string Text)>();
        foreach (AdminEntry entry in entries)
        {
            try
            {
                if (Prepare(entry.Resource, entry.Path, out string text) is { } error)
                    errors.Add(error);
                else
                    texts.Add((entry, text));
            }
            // Prepare не вернул файлу прежний текст (RestoreFailedException): дальше не готовим, файл назван.
            catch (RestoreFailedException e)
            {
                errors.Add(e.Message);
                break;
            }
        }

        if (errors.Count > 0)
        {
            errors.Add("Ни один файл не записан.");
            return errors;
        }

        var written = new List<AdminEntry>();
        var failed = new List<string>();
        foreach ((AdminEntry entry, string text) in texts)
        {
            try
            {
                WriteFile(ProjectSettings.GlobalizePath(entry.Path), text);
            }
            // Любая ошибка ввода-вывода (IOException, UnauthorizedAccessException): файл не записан и не тронут
            // (WriteFile подменяет его целиком), идём дальше.
            catch (Exception e)
            {
                errors.Add($"{entry.Path}: не записан ({e.Message}).");
                failed.Add(entry.Path);
                continue;
            }

            entry.Dirty = false;
            written.Add(entry);
            if (RefreshesCache(entry.Resource))
                RefreshCache(entry.Path);
        }

        if (failed.Count > 0)
        {
            string done = written.Count == 0 ? "ничего" : string.Join(", ", written.Select(e => e.Path));
            errors.Add($"Записаны: {done}. Не записаны: {string.Join(", ", failed)}.");
        }

        if (written.Count > 0)
            WriteSnapshot();
        GD.Print($"Админка: запись {written.Count} файлов вместе с проверкой и снимком — {Time.GetTicksMsec() - started} мс.");
        foreach (AdminEntry entry in written)
            Changed?.Invoke(entry);
        return errors;
    }

    // Пишет один ресурс сразу (копия и её список): готовит текст и записывает его. null — записано.
    private static string? Write(Resource resource, string path, bool refreshCache)
    {
        if (Prepare(resource, path, out string text) is { } error)
            return error;
        WriteFile(ProjectSettings.GlobalizePath(path), text);
        if (refreshCache)
            RefreshCache(path);
        return null;
    }

    // Готовит текст файла ресурса и возвращает файл к прежнему состоянию. null — текст готов.
    // ResourceSaver пишет только в файл, поэтому текст получается записью в свой же путь: только там движок
    // сохраняет id подресурсов и внешних ссылок (запись в другой файл даёт новые id и uid, склейки бы не было).
    // Сразу после этого прежний текст возвращается на место, а нового файла (копии) не остаётся.
    private static string? Prepare(Resource resource, string path, out string text)
    {
        text = "";
        string file = ProjectSettings.GlobalizePath(path);
        string? oldText = File.Exists(file) ? File.ReadAllText(file) : null;
        try
        {
            Error error = ResourceSaver.Save(resource, path);
            if (error != Error.Ok)
                return $"{path}: текст не подготовлен ({error}).";
            if (oldText != null)
                KeepReadableDiff(resource, path, file, oldText);
            text = File.ReadAllText(file);
            return null;
        }
        catch (Exception e)
        {
            return $"{path}: текст не подготовлен ({e.Message}).";
        }
        finally
        {
            try
            {
                if (oldText != null)
                    WriteFile(file, oldText);
                else if (File.Exists(file))
                    File.Delete(file);
            }
            catch (Exception e)
            {
                // Исключение из finally заменяет возврат: вызывающий узнает, какой файл мог остаться с новым текстом.
                throw new RestoreFailedException(
                    $"{path}: прежний текст не вернулся ({e.Message}) — в файле может остаться текст новой записи. "
                    + "Ни один файл намеренно не записан; проверьте этот файл через git diff.", e);
            }
        }
    }

    /// <summary>Подготовка не смогла вернуть файлу прежний текст; сообщение называет файл.</summary>
    private sealed class RestoreFailedException(string message, Exception inner) : IOException(message, inner);

    // Временный файл рядом с настоящим: расширения .admin-tmp Godot не знает и не импортирует, в git он не попадает
    // (.gitignore), а при сбое не остаётся.
    private const string TempSuffix = ".admin-tmp";

    // Пишет файл целиком или не трогает его. File.WriteAllText сначала обрезает файл: ошибка ввода-вывода на середине
    // оставила бы его обрезанным. Поэтому текст пишется во временный файл рядом, а потом подменяет настоящий
    // (File.Move с overwrite — rename на одном диске, как std::filesystem::rename в C++).
    private static void WriteFile(string file, string text)
    {
        string temp = file + TempSuffix;
        try
        {
            File.WriteAllText(temp, text);
            File.Move(temp, file, overwrite: true);
        }
        catch
        {
            if (File.Exists(temp))
                File.Delete(temp);
            throw;
        }
    }

    // Текст движка склеивается с прежним текстом файла (TresText): в диффе только изменённые значения. Склеенный
    // текст проверяется чтением с диска; если он читается не в те же значения, остаётся текст движка.
    private static void KeepReadableDiff(Resource resource, string path, string file, string oldText)
    {
        string saved = File.ReadAllText(file);
        string merged = TresText.Merge(oldText, saved, (_, header, key, oldValue) => MissingValue(resource, header, key, oldValue));
        if (merged == saved)
            return;
        File.WriteAllText(file, merged);
        Resource? check = ResourceLoader.Load(path, "", ResourceLoader.CacheMode.Ignore);
        if (check != null && AdminFields.SameValues(resource, check))
            return;
        File.WriteAllText(file, saved);
        GD.Print($"Админка: {path} записан в формате движка — склейка с прежним текстом не совпала со значениями.");
    }

    // Поле, которое движок выбросил как равное умолчанию: прежнее значение верно — строка остаётся как была (null),
    // иначе — текущее значение в записи Godot (var_to_str пишет числа так же, как .tres).
    private static string? MissingValue(Resource resource, string header, string key, string oldValue)
    {
        Resource? target = header.StartsWith("[resource") ? resource : AdminFields.FindEmbedded(resource, SubResourceId(header));
        if (target == null || !target.GetPropertyList().Any(p => p["name"].AsString() == key))
            return null;
        Variant current = target.Get(key);
        if (current.VariantType == Variant.Type.Object)
            return null;
        string currentText = GD.VarToStr(current);
        return GD.VarToStr(GD.StrToVar(oldValue)) == currentText ? null : currentText;
    }

    private static string SubResourceId(string header)
    {
        int start = header.IndexOf("id=\"", StringComparison.Ordinal);
        if (start < 0)
            return "";
        start += 4;
        int end = header.IndexOf('"', start);
        return end < 0 ? "" : header[start..end];
    }

    /// <summary>
    /// Обновлять ли закешированный экземпляр после записи. Враги и способности — да: игра читает их поля прямо
    /// из ресурса, следующий заход возьмёт новые числа. Предметы и карта добычи — нет: из них игра один раз за
    /// запуск строит записи Core (справочник предметов в <c>Session</c>, списки баз и бонусов в
    /// <see cref="ItemDatabaseDef"/>, таблицы врагов в <see cref="LootTableMapDef"/>). Обновлённый наполовину,
    /// кеш дал бы смесь: магазин выдал бы предмет с новым разбросом бонуса, а справочник проверял бы его по старому.
    /// Поэтому до перезапуска игра целиком работает на старых предметах, после — на новых.
    /// Классы героя и список классов — тоже нет: правила профиля (<c>ProfileRules</c>) <c>Session</c> строит один раз
    /// при запуске, а меню и лагерь читают список из ресурса. Новый класс появился бы в меню, а новая игра за него
    /// не началась бы.
    /// </summary>
    public static bool RefreshesCache(Resource resource) =>
        resource is not (ItemDatabaseDef or ItemBaseDef or AffixDef or NamedItemDef or LootTableMapDef
            or HeroClassDef or ProfileRulesDef);

    // Игра держит загруженный ресурс в кеше, и все, кто его загрузил, видят один объект (CLAUDE.md, «Данные», 3).
    // CacheMode.Replace читает файл заново в тот же объект: следующий заход возьмёт новые числа. Если ресурса
    // в кеше нет, обновлять нечего — игра прочитает файл, когда он ей понадобится.
    private static void RefreshCache(string path)
    {
        if (ResourceLoader.HasCached(path))
            ResourceLoader.Load(path, "", ResourceLoader.CacheMode.Replace);
    }

    // Снимок баланса пишется из свежей копии данных с диска: в кешированных списках записи Core построены до правки.
    private void WriteSnapshot()
    {
        var fresh = new AdminGraph();
        string? problem = new BalanceSnapshot(fresh.Load).Write();
        SnapshotProblem = problem is null
            ? ""
            : $"Снимок баланса не перезаписан: {problem} Перезапишите его командой из корня репозитория: "
              + BalanceSnapshot.RewriteCommand;
        if (problem is null)
            GD.Print($"Админка: снимок баланса перезаписан ({BalanceSnapshot.SnapshotPath}).");
    }

    // ---------- Копия ----------

    /// <summary>Id всех файлов данных: копия получает Id, которого нет ни у одного <c>*Def</c>.</summary>
    public static HashSet<string> TakenIds()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        CollectIds(AdminGraph.DataRoot.TrimSuffix("/"), ids);
        return ids;
    }

    private static void CollectIds(string dir, HashSet<string> ids)
    {
        foreach (string file in DirAccess.GetFilesAt(dir))
        {
            if (file.GetExtension() == "tres")
                ids.Add(file.GetBaseName());
        }

        foreach (string sub in DirAccess.GetDirectoriesAt(dir))
            CollectIds(dir.PathJoin(sub), ids);
    }

    /// <summary>Что мешает копировать этот ресурс при любом Id; <c>null</c> — ничего.</summary>
    public string? CopyBlocker(AdminEntry source)
    {
        if (!CanWrite)
            return WriteBlockedReason;
        // Копия проверяется по графу админки целиком: с чужими несохранёнными правками ошибка пришла бы про
        // другой ресурс, а запись копии и списка унесла бы в файл половину правок списка.
        if (HasUnsaved)
            return UnsavedCopyHint;
        if (source.Resource is AffixDef affix && PoolsWith(affix).Count == 0)
            return "Бонус не стоит ни в одном наборе слотов (только у именных): копию некуда записать.";
        return null;
    }

    /// <summary>Что мешает создать копию с этим Id; <c>null</c> — можно.</summary>
    public string? CopyProblem(AdminEntry source, string newId)
    {
        if (CopyBlocker(source) is { } blocker)
            return blocker;
        if (DataId.Problem(newId, TakenIds()) is { } problem)
            return problem;
        string path = source.Path.GetBaseDir().PathJoin(newId + ".tres");
        return File.Exists(ProjectSettings.GlobalizePath(path)) ? $"Файл {path} уже есть." : null;
    }

    /// <summary>
    /// Копия ресурса под новым Id рядом с исходным файлом. Подресурсы копируются глубоко, ссылки на другие файлы
    /// остаются ссылками. Копия регистрируется в своём списке (базы, наборы бонусов исходного, именные, набор
    /// способностей, карта добычи с таблицей исходного врага, классы правил профиля) и пишется вместе с ним. Сам враг
    /// в волны не попадает. У копии класса стартовые предметы пусты: предметы исходного принадлежат другому классу.
    /// </summary>
    /// <returns>Новая строка списка или текст ошибки (тогда на диске ничего не изменилось).</returns>
    public (AdminEntry? Copy, List<string> Errors) CreateCopy(AdminEntry source, string newId)
    {
        if (CopyProblem(source, newId) is { } problem)
            return (null, [problem]);
        ulong started = Time.GetTicksMsec();

        string path = source.Path.GetBaseDir().PathJoin(newId + ".tres");
        // Duplicate(true) копирует подресурсы без файла, а ресурсы с файлом (ссылки) оставляет общими.
        var copy = (Resource)source.Resource.Duplicate(true);
        copy.Set("Id", newId);
        if (copy is HeroClassDef heroClass)
        {
            heroClass.StartingWeapon1 = "";
            heroClass.StartingWeapon2 = "";
            heroClass.StartingShield = "";
        }

        _graph.Adopt(copy, path);

        (Resource list, string listPath, Action undo) = Register(source, copy, newId);
        bool written = false;
        try
        {
            // Карта добычи проверяется вместе с папкой врагов на диске: файл врага должен быть записан до проверки.
            if (source.Tab == AdminTab.Enemies)
            {
                if (Write(copy, path, refreshCache: false) is { } writeError)
                    return Fail([writeError]);
                written = true;
            }

            List<string> errors = _validator.Validate(this, [copy, list],
                itemsChanged: source.Tab != AdminTab.Abilities, abilitiesChanged: source.Tab == AdminTab.Abilities);
            if (errors.Count > 0)
                return Fail(errors);

            if (!written && Write(copy, path, refreshCache: false) is { } error)
                return Fail([error]);
            written = true;
            if (Write(list, listPath, RefreshesCache(list)) is { } listError)
                return Fail([listError, $"копия {path} удалена: список не записался."]);
        }
        catch (Exception e)
        {
            return Fail([$"{e.GetType().Name}: {e.Message}"]);
        }

        AdminEntry entry = source.Tab switch
        {
            AdminTab.Items => AddItem(copy),
            AdminTab.Abilities => AddAbility((AbilityDef)copy),
            AdminTab.Classes => AddClass((HeroClassDef)copy),
            _ => AddEnemy((EnemyDef)copy),
        };
        RefreshNotesAfter(entry);
        WriteSnapshot();
        GD.Print($"Админка: копия {path} с проверкой и снимком — {Time.GetTicksMsec() - started} мс.");
        Changed?.Invoke(entry);
        return (entry, []);

        // Откат: копия уходит из списка и графа, записанный файл удаляется.
        (AdminEntry?, List<string>) Fail(List<string> errors)
        {
            undo();
            _graph.Forget(path);
            if (written)
                File.Delete(ProjectSettings.GlobalizePath(path));
            return (null, errors);
        }
    }

    // Ставит копию в список своего вида. Возвращает список, путь его файла и откат.
    private (Resource List, string Path, Action Undo) Register(AdminEntry source, Resource copy, string newId)
    {
        switch (source.Resource)
        {
            case ItemBaseDef:
                Database.Bases.Add((ItemBaseDef)copy);
                return (Database, Database.ResourcePath, () => Database.Bases.Remove((ItemBaseDef)copy));
            case AffixDef affix:
                List<Godot.Collections.Array<AffixDef>> pools = PoolsWith(affix);
                foreach (Godot.Collections.Array<AffixDef> pool in pools)
                    pool.Add((AffixDef)copy);
                return (Database, Database.ResourcePath, () => pools.ForEach(p => p.Remove((AffixDef)copy)));
            case NamedItemDef:
                Database.NamedItems.Add((NamedItemDef)copy);
                return (Database, Database.ResourcePath, () => Database.NamedItems.Remove((NamedItemDef)copy));
            case AbilityDef:
                Pool.Abilities.Add((AbilityDef)copy);
                return (Pool, Pool.ResourcePath, () => Pool.Abilities.Remove((AbilityDef)copy));
            case HeroClassDef:
                ProfileRules.Classes.Add((HeroClassDef)copy);
                return (ProfileRules, ProfileRules.ResourcePath, () => ProfileRules.Classes.Remove((HeroClassDef)copy));
            case EnemyDef enemy:
                var row = new LootTableEntryDef { EnemyId = newId, Table = TableOf(enemy) };
                LootMap.Entries.Add(row);
                return (LootMap, LootMap.ResourcePath, () => LootMap.Entries.Remove(row));
            default:
                throw new InvalidOperationException($"{source.Path}: копии ресурсов {AdminFields.TypeOf(source.Resource)} не делаются.");
        }
    }

    // ---------- Свежие оболочки списков для проверок и записей Core ----------

    // ItemDatabaseDef и LootTableMapDef строят записи Core один раз и держат их: после правки копии записи устарели бы.
    // Duplicate(false) даёт новый объект с теми же списками (элементы — те же копии графа) и пустым кешем.
    public ItemDatabaseDef FreshDatabase() => Fresh(Database);

    public LootTableMapDef FreshLootMap() => Fresh(LootMap);

    public AbilityPoolDef FreshPool() => Fresh(Pool);

    private static T Fresh<T>(T resource)
        where T : Resource
    {
        var copy = (T)resource.Duplicate(false);
        // Путь нужен проверке «Id равен имени файла»; кеш ресурсов он не трогает.
        copy.SetPathCache(resource.ResourcePath);
        return copy;
    }

    // ---------- Превью ----------

    /// <summary>Названия баз, бонусов, именных и классов для ячейки и подсказки предмета — из копий админки.</summary>
    public ItemDatabaseTexts Texts() => new(Database, ProfileRules.Classes);

    /// <summary>
    /// Экземпляр предмета, каким его увидит игрок: база — эпическая уровня <paramref name="level"/> со случайными
    /// бонусами своего набора (зерно постоянное); бонус — предмет первой базы, в чьём наборе он стоит, с одним этим
    /// бонусом; именной — его предмет. <c>null</c> и текст — если запись не строится (данные неверны).
    /// </summary>
    public (ItemInstance? Item, string Problem) PreviewItem(AdminEntry entry, int level)
    {
        try
        {
            var rng = new Random(1);
            ItemDatabaseDef database = FreshDatabase();
            switch (entry.Resource)
            {
                case ItemBaseDef def:
                {
                    ItemBaseSpec spec = def.ToSpec();
                    return (ItemGenerator.Generate(spec, level, Rarity.Epic, database.AffixesFor(spec), rng), "");
                }
                case AffixDef affix:
                {
                    ItemBaseDef? host = Database.Bases.FirstOrDefault(b => b != null && database.AffixesFor(b.ToSpec())
                        .Any(a => a.Id == affix.Id));
                    if (host == null)
                        return (null, "Бонус не стоит ни в одном наборе слотов: на случайном предмете он не выпадет.");
                    return (ItemGenerator.Generate(host.ToSpec(), level, Rarity.Uncommon, [affix.ToSpec()], rng), "");
                }
                case NamedItemDef named:
                    return (named.ToSpec().Create(level), "");
                default:
                    return (null, "");
            }
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return (null, $"Предмет не строится: {e.Message}");
        }
    }

    /// <summary>Название применяемой, которую улучшает усиление (для карточки выбора); <c>null</c> — нет такой.</summary>
    public string? UpgradeTargetTitle(AbilityDef def)
    {
        AbilityDef? target = Pool.Abilities.FirstOrDefault(a => a != null && a.Id == def.Upgrades);
        return target == null ? null : string.IsNullOrEmpty(target.DisplayName) ? target.Id : target.DisplayName;
    }

    /// <summary>Сцена, из которой враг появляется в волнах; <c>null</c> — его нет ни в одной волне.</summary>
    public PackedScene? EnemyScene(AdminEntry entry) => _enemyScenes.GetValueOrDefault(entry.Id);

    /// <summary>Таблица добычи врага по карте админки: своя строка или таблица по умолчанию.</summary>
    public LootTableDef? TableOf(EnemyDef enemy) =>
        LootMap.Entries.FirstOrDefault(e => e != null && e.EnemyId == enemy.Id)?.Table ?? LootMap.DefaultTable;

    /// <summary>Есть ли у врага своя строка в карте добычи.</summary>
    public bool HasLootRow(EnemyDef enemy) => LootMap.Entries.Any(e => e != null && e.EnemyId == enemy.Id);

    // ---------- Строки списков ----------

    private AdminEntry AddItem(Resource def)
    {
        (int kind, string text) = def switch
        {
            ItemBaseDef b => (1, $"база: {AdminLabels.EnumValue(b.Slot.ToString())}"),
            AffixDef => (2, "бонус"),
            _ => (3, "именной"),
        };
        var entry = new AdminEntry(AdminTab.Items, def, kind, text);
        _entries.Add(entry);
        return entry;
    }

    private AdminEntry AddAbility(AbilityDef def)
    {
        (int kind, string text) = def.Kind switch
        {
            AbilityKind.Active => (1, "применяемая"),
            AbilityKind.Upgrade => (4, "усиление"),
            _ when def.Weapon != AbilityDef.AnyWeapon => (3, "способность оружия: " + AdminLabels.EnumValue(((WeaponType)def.Weapon).ToString())),
            _ => (2, "пассивная"),
        };
        var entry = new AdminEntry(AdminTab.Abilities, def, kind, text);
        _entries.Add(entry);
        return entry;
    }

    private AdminEntry AddEnemy(EnemyDef def)
    {
        string type = AdminFields.TypeOf(def);
        string text = type switch
        {
            nameof(EliteWarriorDef) => "усиленный",
            nameof(MageDef) => "маг",
            nameof(ArcherDef) => "стрелок",
            nameof(BossDef) => "босс",
            nameof(EnemyDef) => "обычный",
            _ => type,
        };
        int kind = EnemyKinds.IndexOf(text);
        if (kind < 0)
        {
            EnemyKinds.Add(text);
            kind = EnemyKinds.Count - 1;
        }

        var entry = new AdminEntry(AdminTab.Enemies, def, kind, text);
        _entries.Add(entry);
        return entry;
    }

    private AdminEntry AddClass(HeroClassDef def)
    {
        var entry = new AdminEntry(AdminTab.Classes, def, def.HasShieldSlot ? 1 : 2, "класс героя");
        _entries.Add(entry);
        return entry;
    }

    // Пометки изменённого ресурса; пометки классов зависят и от баз предметов (чьё оружие), поэтому после правки
    // предмета или класса пересчитываются у всех классов.
    private void RefreshNotesAfter(AdminEntry entry)
    {
        RefreshNotes(entry);
        if (entry.Tab is not (AdminTab.Items or AdminTab.Classes))
            return;
        foreach (AdminEntry heroClass in EntriesOf(AdminTab.Classes))
            RefreshNotes(heroClass);
    }

    // Пометки о месте в игре: стоит ли враг в волнах, может ли предмет выпасть, предлагается ли способность.
    private void RefreshNotes(AdminEntry entry)
    {
        entry.Notes.Clear();
        switch (entry.Resource)
        {
            case EnemyDef enemy:
                if (!_enemiesInWaves.Contains(enemy.Id))
                    entry.Notes.Add("Не стоит ни в одной волне: в заходе не появится, пока его не поставят в волну (сцена врага с этим EnemyDef в WaveGroupDef).");
                if (!HasLootRow(enemy))
                    entry.Notes.Add("Нет строки в карте добычи: в игре у него таблица по умолчанию.");
                break;
            case ItemBaseDef b when !Database.Bases.Contains(b):
                entry.Notes.Add("Базы нет в списке Bases: она нигде не выпадает.");
                break;
            case AffixDef affix when PoolsWith(affix).Count == 0:
                entry.Notes.Add("Бонус не стоит ни в одном наборе слотов: на случайных предметах не выпадает, есть только у именных.");
                break;
            case NamedItemDef named:
                if (!Database.NamedItems.Contains(named))
                    entry.Notes.Add("Именного нет в списке NamedItems: он нигде не выпадает.");
                else if (!LootMap.Entries.Any(e => e?.Table is { NamedChance: > 0f }) && LootMap.DefaultTable is not { NamedChance: > 0f })
                    entry.Notes.Add("Ни в одной таблице добычи нет шанса именного: он нигде не выпадает.");
                break;
            case HeroClassDef heroClass:
                if (string.IsNullOrWhiteSpace(heroClass.StartingWeapon1) && string.IsNullOrWhiteSpace(heroClass.StartingWeapon2))
                    entry.Notes.Add("У класса нет стартового оружия: новая игра за него начнётся с пустыми руками.");
                if (!Database.Bases.Any(b => b != null && b.Slot == ItemSlot.Weapon && b.HeroClass == heroClass.Id))
                    entry.Notes.Add("Нет ни одной базы оружия этого класса. Скопируйте базу на вкладке «Предметы», поставьте копии этот класс и выберите её здесь.");
                break;
            case AbilityDef ability when !Pool.Abilities.Contains(ability):
                entry.Notes.Add("Способности нет в наборе ability_pool: в заходе её не предложат.");
                break;
        }
    }

    // ---------- Выбор по Id ----------

    /// <summary>
    /// Пункты выбора для строкового поля, в котором лежит Id другого ресурса: класс базы предмета, стартовые оружие
    /// и щит класса (только базы этого класса). <c>null</c> — поле обычное. Текущее значение, которого в списке нет,
    /// остаётся отдельным пунктом: карточка не прячет неверные данные.
    /// </summary>
    public IReadOnlyList<(string Label, string Value)>? ChoicesFor(Resource resource, string property)
    {
        IEnumerable<(string, string)>? options = (resource, property) switch
        {
            (ItemBaseDef, nameof(ItemBaseDef.HeroClass)) => ProfileRules.Classes.Where(c => c != null)
                .Select(c => ($"{c.Title} — {c.Id}", c.Id)),
            (HeroClassDef c, nameof(HeroClassDef.StartingWeapon1) or nameof(HeroClassDef.StartingWeapon2)) =>
                BasesOf(c, ItemSlot.Weapon),
            (HeroClassDef c, nameof(HeroClassDef.StartingShield)) => BasesOf(c, ItemSlot.Shield),
            _ => null,
        };
        if (options == null)
            return null;

        var choices = new List<(string Label, string Value)> { ("нет", "") };
        choices.AddRange(options);
        string current = resource.Get(property).AsString();
        if (choices.All(c => c.Value != current))
            choices.Add(($"{current} — нет в списке", current));
        return choices;
    }

    private IEnumerable<(string, string)> BasesOf(HeroClassDef heroClass, ItemSlot slot) => Database.Bases
        .Where(b => b != null && b.Slot == slot && b.HeroClass == heroClass.Id)
        .Select(b => ($"{(string.IsNullOrEmpty(b.DisplayName) ? b.Id : b.DisplayName)} — {b.Id}", b.Id));

    // ---------- Вспомогательное ----------

    // Наборы бонусов по слотам, в которых стоит этот бонус (по ссылке).
    private List<Godot.Collections.Array<AffixDef>> PoolsWith(AffixDef affix) =>
        AffixPools().Where(p => p.Contains(affix)).ToList();

    private Godot.Collections.Array<AffixDef>[] AffixPools() =>
    [
        Database.MeleeWeaponAffixes, Database.RangedWeaponAffixes, Database.MagicWeaponAffixes,
        Database.ShieldAffixes, Database.HelmetAffixes, Database.ChestAffixes, Database.BootsAffixes,
        Database.AmuletAffixes,
    ];

    // Все бонусы: из наборов слотов и у именных, каждый ресурс один раз, по порядку наборов.
    private IEnumerable<AffixDef> AllAffixes()
    {
        var seen = new HashSet<AffixDef>(ReferenceEqualityComparer.Instance);
        foreach (AffixDef? def in AffixPools().SelectMany(p => p).Concat(Database.NamedAffixDefs()))
        {
            if (def != null && seen.Add(def))
                yield return def;
        }
    }

    private T LoadAs<T>(string path)
        where T : Resource =>
        _graph.Load(path) as T ?? throw new InvalidOperationException($"{path} не загрузился как {typeof(T).Name}.");
}
