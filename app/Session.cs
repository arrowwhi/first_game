using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Game.Core.Items;
using Game.Core.Progression;
using Game.Core.Save;
using Game.Items;
using Game.Shared;
using Godot;

namespace Game.App;

/// <summary>
/// Автозагрузка с профилем героя (DESIGN.md, 10): держит <see cref="HeroProfile"/>, правила профиля, справочник
/// предметов и параметры следующего захода, читает и пишет файл сохранения (<c>user://save.json</c>).
/// <para>
/// Игровой логики здесь нет: перевод профиля в JSON и проверка данных — в <c>core/Save</c>, здесь только файл.
/// Читают её только корневые скрипты экранов (CLAUDE.md, правило 6 зависимостей).
/// </para>
/// Зарегистрирована сценой <c>app/session.tscn</c>: так ресурсы правил приходят через <c>[Export]</c>.
/// Для проверок экземпляр создаётся и вручную: <c>new Session { SavePath = ... }</c>, затем
/// <see cref="Setup"/> и добавление в дерево.
/// </summary>
public partial class Session : Node
{
    /// <summary>Путь сохранения по умолчанию.</summary>
    public const string DefaultSavePath = "user://save.json";

    /// <summary>Путь узла автозагрузки в дереве: автозагрузки — дети корня с именем из <c>project.godot</c>.</summary>
    public const string AutoloadPath = "/root/Session";

    // Сколько номеров перебирать для копии повреждённого файла, если имена с той же секундой уже заняты.
    private const int MaxCorruptCopyAttempts = 100;

    [Export] private ProfileRulesDef _profileRules = null!;
    [Export] private ItemDatabaseDef _itemDatabase = null!;

    // Путь файла новой версии, из-за которого запрещена запись; null — запись разрешена.
    private string? _blockedSavePath;

    /// <summary>Сохранение профиля прошло успешно.</summary>
    [Signal] public delegate void SavedEventHandler();

    /// <summary>Сохранить не удалось; старый файл не тронут. Аргумент — текст ошибки.</summary>
    [Signal] public delegate void SaveFailedEventHandler(string message);

    /// <summary>
    /// Файл сохранения не загрузился: взят новый профиль, файл отложен рядом (у версии новее этой сборки — не тронут,
    /// запись запрещена, см. <see cref="IsSaveBlocked"/>). Аргументы — число
    /// <see cref="SaveError"/> и текст ошибки. Подробности — <see cref="LastLoad"/>.
    /// </summary>
    [Signal] public delegate void LoadFailedEventHandler(int error, string message);

    /// <summary>
    /// <see cref="Profile"/> заменён другим объектом: новая игра или загрузка (удачная или нет).
    /// Тот, кто держал ссылки на части старого профиля, берёт их заново.
    /// </summary>
    [Signal] public delegate void ProfileReplacedEventHandler();

    /// <summary>
    /// Путь файла сохранения: <c>user://…</c> или абсолютный. Папка должна существовать: <c>user://</c> создаёт
    /// сам Godot, другие папки Session не создаёт. Менять до добавления в дерево.
    /// </summary>
    [Export] public string SavePath { get; set; } = DefaultSavePath;

    /// <summary>Профиль героя. Не <c>null</c> после <c>_Ready</c>.</summary>
    public HeroProfile Profile { get; private set; } = null!;

    /// <summary>Правила профиля из <c>profile_rules.tres</c>. Не <c>null</c> после <c>_Ready</c>.</summary>
    public ProfileRules ProfileRules { get; private set; } = null!;

    /// <summary>
    /// Классы героя из правил, в порядке данных: имена для выбора класса в меню и в лагере (DESIGN.md, 6.6).
    /// Не <c>null</c> после <c>_Ready</c>.
    /// </summary>
    public IReadOnlyList<HeroClassDef> Classes => _profileRules.Classes;

    /// <summary>Ресурс класса по номеру; <c>null</c> — такого класса нет в правилах.</summary>
    public HeroClassDef? FindClass(HeroClass heroClass) => _profileRules.FindClass(heroClass);

    /// <summary>Справочник баз и бонусов предметов для загрузки. Не <c>null</c> после <c>_Ready</c>.</summary>
    public IItemCatalog Catalog { get; private set; } = null!;

    /// <summary>
    /// Id уровня следующего захода; пусто, пока не выбран (<see cref="TrySelectRun"/>). Читает корень захода <c>Main</c>:
    /// по победе отмечает пройденную ступень, если Id совпадает с уровнем захода.
    /// </summary>
    public string SelectedLevelId { get; private set; } = "";

    /// <summary>
    /// Ступень сложности следующего захода, по умолчанию 1. Читает корень захода <c>Main</c>: уровень предметов добычи
    /// и отметка пройденной ступени по победе. Множители ступени к врагам заход пока не применяет.
    /// </summary>
    public int SelectedTier { get; private set; } = 1;

    /// <summary>
    /// Заход сыгран, ассортимент магазина пора обновить. Ставит корень захода <c>Main</c>, когда сцену захода убирают;
    /// лагерь при входе обновляет ассортимент и снимает флаг. Только в памяти: перезапуск игры без захода даёт
    /// ассортимент из файла.
    /// </summary>
    public bool ShopRestockDue { get; set; }

    /// <summary>
    /// Зерно <see cref="ShopRandom"/>: <c>System.Environment.TickCount</c> (миллисекунды с загрузки системы),
    /// взятый при создании Session, то есть при запуске игры. Так зерно меняется от запуска к запуску.
    /// </summary>
    public int ShopSeed { get; } = System.Environment.TickCount;

    /// <summary>
    /// Генератор ассортимента магазина (только <see cref="Random"/>, CLAUDE.md, «Слои и сборки», 6). Создаётся
    /// при первом обращении от <see cref="ShopSeed"/> и живёт, пока работает игра.
    /// </summary>
    public Random ShopRandom => _shopRandom ??= new Random(ShopSeed);

    private Random? _shopRandom;

    /// <summary>Итог последнего <see cref="Load"/> (в том числе при запуске); <c>null</c>, если загрузки не было.</summary>
    public SessionLoadResult? LastLoad { get; private set; }

    /// <summary>Ошибка последней загрузки; <c>null</c>, если она удалась, файла не было или загрузки не было.</summary>
    public SaveError? LastLoadError => LastLoad?.Error;

    /// <summary>Предупреждения последней загрузки; пусто, если их не было.</summary>
    public IReadOnlyList<SaveWarning> LastLoadWarnings => LastLoad?.Warnings ?? Array.Empty<SaveWarning>();

    /// <summary>Текст ошибки последнего <see cref="Save"/>; <c>null</c>, если он удался или ещё не вызывался.</summary>
    public string? LastSaveError { get; private set; }

    /// <summary>Есть ли файл сохранения.</summary>
    public bool HasSave => File.Exists(GlobalSavePath);

    /// <summary>
    /// Запись запрещена: файл сохранения сделан более новой версией игры (<see cref="SaveError.UnsupportedVersion"/>)
    /// и лежит нетронутым. <see cref="Save"/> возвращает <c>false</c>, пока игрок явно не начнёт заново
    /// (<see cref="NewGame"/>) или файл не загрузится.
    /// </summary>
    public bool IsSaveBlocked => _blockedSavePath is not null;

    // GlobalizePath переводит user:// и res:// в путь системы; абсолютный путь возвращает как есть.
    private string GlobalSavePath => ProjectSettings.GlobalizePath(SavePath);

    /// <summary>Ресурсы для экземпляра, созданного кодом. Вызывать до добавления в дерево.</summary>
    public void Setup(ProfileRulesDef profileRules, ItemDatabaseDef itemDatabase)
    {
        _profileRules = profileRules;
        _itemDatabase = itemDatabase;
    }

    /// <summary>
    /// Сколько миллисекунд ждать финализаторы .NET при выходе. Ожидание ограничено, чтобы выход не мог зависнуть.
    /// </summary>
    private const int ExitFinalizersTimeoutMs = 2000;

    public override void _Notification(int what)
    {
        if (what == NotificationPredelete)
            FlushManagedGarbage();
    }

    // Выход из игры. Автозагрузка — первый ребёнок корня, а корень удаляет детей с конца, поэтому Session
    // удаляется последней: остальные узлы уже уничтожены, их обёртки C# стали мусором.
    // Если сборка мусора .NET сама попадёт на разборку дерева, её поток финализаторов освободит ресурсы Godot
    // (формы, сцены) уже после остановки физического сервера. Движок тогда пишет
    // «RID allocations of type 'GodotShape3D' were leaked at exit», изредка падает на мьютексе.
    // Поэтому мусор собирается здесь, пока серверы живы. На C++ это «дождаться фонового потока (join)
    // раньше, чем разрушится то, чем он пользуется».
    private static void FlushManagedGarbage()
    {
        GC.Collect();
        Task.Run(GC.WaitForPendingFinalizers).Wait(ExitFinalizersTimeoutMs);
    }

    /// <summary>
    /// Запуск: правила и справочник из ресурсов, затем профиль. Есть файл — <see cref="Load"/>
    /// (не загрузился — новый профиль), нет файла — новый профиль в памяти. На диск при запуске ничего не пишется.
    /// </summary>
    public override void _Ready()
    {
        if (_profileRules == null || _itemDatabase == null)
            throw new InvalidOperationException("Session: не заданы _profileRules или _itemDatabase.");

        ProfileRules = _profileRules.ToSpec();
        Catalog = _itemDatabase.BuildCatalog();

        if (HasSave)
            Load();
        else
            NewGame(ProfileRules.DefaultClass);
    }

    /// <summary>
    /// Новый профиль выбранного класса (DESIGN.md, 6.6): уровень 1, надет стартовый набор класса, рюкзак пуст,
    /// открыта ступень 1. Выбор захода сбрасывается. На диск не пишет: файл появится при первом <see cref="Save"/>.
    /// <para>
    /// ЧЕРНОВИК. Если запись запрещена (<see cref="IsSaveBlocked"/>), это и есть явное «начать заново»: файл новой
    /// версии откладывается рядом, как повреждённый (<c>save.corrupt-&lt;время&gt;.json</c>), и запрет снимается.
    /// Не удалось отложить — запрет остаётся, чтобы следующий <see cref="Save"/> не затёр файл.
    /// </para>
    /// </summary>
    /// <param name="heroClass">Класс героя; есть в правилах профиля.</param>
    /// <exception cref="ArgumentException">Класса нет в правилах профиля.</exception>
    public void NewGame(HeroClass heroClass)
    {
        if (ProfileRules.FindClass(heroClass) is null)
            throw new ArgumentException($"Session: класса {heroClass} нет в правилах профиля.", nameof(heroClass));

        if (_blockedSavePath is { } blocked)
        {
            if (!File.Exists(blocked))
                _blockedSavePath = null;
            else if (MoveAside(blocked) is { } copyPath)
            {
                GD.Print($"Session: новая игра, сохранение новой версии {blocked} отложено в {copyPath}.");
                _blockedSavePath = null;
            }
        }

        // Новый герой — со стартовым набором класса, лагерь сразу показывает его надетым.
        ReplaceProfile(HeroProfile.CreateNew(ProfileRules, Catalog, heroClass));
    }

    /// <summary>
    /// Читает профиль из файла.
    /// <list type="bullet">
    /// <item>Удалось — профиль заменён, предупреждения в итоге и в <see cref="LastLoadWarnings"/>.</item>
    /// <item>Файла нет — ничего не меняется, <see cref="SessionLoadResult.FileMissing"/>.</item>
    /// <item>Файл не загрузился (не читается, повреждён, нет поля, неверные значения) — файл
    /// отложен рядом под именем <c>save.corrupt-&lt;время&gt;.json</c>, взят новый профиль, приходит
    /// <see cref="LoadFailedEventHandler">LoadFailed</see>.</item>
    /// <item>Файл новее этой сборки (<see cref="SaveError.UnsupportedVersion"/>) — файл не трогается, взят новый
    /// профиль, запись запрещена (<see cref="IsSaveBlocked"/>), приходит LoadFailed.</item>
    /// </list>
    /// </summary>
    public SessionLoadResult Load()
    {
        string path = GlobalSavePath;
        if (!File.Exists(path))
        {
            LastLoad = SessionLoadResult.Missing($"Файла сохранения нет: {path}.");
            return LastLoad;
        }

        string json;
        try
        {
            json = File.ReadAllText(path, Encoding.UTF8);
        }
        // when — фильтр исключения: ловятся только ошибки ввода-вывода и прав, остальное летит дальше.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return FailLoad(path, SaveError.Corrupted, $"Файл сохранения не читается: {e.Message}");
        }

        SaveResult<SaveData> data = SaveSerializer.TryFromJson(json);
        if (!data.IsSuccess)
            return FailLoad(path, data.Error!.Value, data.ErrorMessage);

        SaveResult<HeroProfile> restored = SaveMapper.Restore(data.Value, ProfileRules, Catalog);
        if (!restored.IsSuccess)
            return FailLoad(path, restored.Error!.Value, restored.ErrorMessage);

        foreach (SaveWarning warning in restored.Warnings)
            GD.PushWarning($"Session: {path}: {warning.Kind}: {warning.Message}");

        LastLoad = SessionLoadResult.Loaded(restored.Warnings);
        _blockedSavePath = null;
        ReplaceProfile(restored.Value);
        return LastLoad;
    }

    /// <summary>
    /// Записывает профиль в файл. Сначала во временный <c>save.json.tmp</c> в той же папке, затем заменой.
    /// При сбое старый файл остаётся каким был, ошибка — в <see cref="LastSaveError"/> и сигнале SaveFailed.
    /// Пока запись запрещена (<see cref="IsSaveBlocked"/>), файл не трогается и возвращается <c>false</c>.
    /// </summary>
    /// <returns><c>true</c> — записано.</returns>
    public bool Save()
    {
        string path = GlobalSavePath;
        if (_blockedSavePath is not null)
            return FailSave($"Сохранение {_blockedSavePath} сделано более новой версией игры, запись запрещена, "
                + "чтобы его не затереть. Обновите игру или начните новую игру: тогда старый файл будет отложен рядом.");

        // null, пока путь временного файла не вычислен: имя из пути вроде "user://" даёт исключение уже здесь.
        string? tempPath = null;
        try
        {
            tempPath = Path.Combine(Path.GetDirectoryName(path) ?? "", SaveFileNames.TempName(Path.GetFileName(path)));
            string json = SaveSerializer.ToJson(SaveMapper.Capture(Profile));
            // UTF-8 без метки BOM: так файл читается любым редактором и парсером JSON.
            byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json);

            // using — поток закрывается в конце блока, как деструктор в C++. FileMode.Create перезаписывает
            // временный файл, оставшийся от прерванной записи. System.IO.FileAccess написан полностью: у Godot есть
            // свой класс FileAccess.
            using (var stream = new FileStream(tempPath, FileMode.Create, System.IO.FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                // flushToDisk: true — fsync: данные на диске до замены, иначе после сбоя питания замена могла бы
                // указать на пустой файл.
                stream.Flush(flushToDisk: true);
            }

            // Замена через System.IO, а не DirAccess.RenameAbsolute. На macOS и Linux .NET делает её одним
            // вызовом rename(2): в пределах одной папки (одной файловой системы) он атомарно подменяет старый файл,
            // и в любой момент на диске лежит либо старое сохранение, либо новое целиком. В Windows это
            // MoveFileEx с заменой. Godot тоже зовёт rename, но возвращает только код Error без текста,
            // а его FileAccess не умеет fsync перед заменой.
            File.Move(tempPath, path, overwrite: true);
        }
        // ArgumentException — NaN или бесконечность в числах профиля (ToJson) или неверный путь.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            if (tempPath is not null)
                TryDelete(tempPath);
            return FailSave($"Не удалось сохранить {path}: {e.Message}");
        }

        LastSaveError = null;
        EmitSignal(SignalName.Saved);
        return true;
    }

    private bool FailSave(string message)
    {
        LastSaveError = message;
        GD.PushError($"Session: {message}");
        EmitSignal(SignalName.SaveFailed, message);
        return false;
    }

    /// <summary>
    /// Выбирает уровень и ступень следующего захода. Ступень должна быть открыта в профиле
    /// (<see cref="DifficultyTiers.IsUnlocked"/>); иначе выбор не меняется.
    /// </summary>
    /// <returns><c>false</c> — пустой Id уровня или ступень не открыта.</returns>
    public bool TrySelectRun(string levelId, int tier)
    {
        if (string.IsNullOrWhiteSpace(levelId) || !Profile.Tiers.IsUnlocked(levelId, tier))
            return false;

        SelectedLevelId = levelId;
        SelectedTier = tier;
        _lastTierByLevel[levelId] = tier;
        return true;
    }

    // ---------- Последняя ступень уровня (шаг 14) ----------

    // Последняя выбранная ступень каждого уровня, пока профиль не заменён. Лагерь возвращает ступень арены, когда игрок
    // уходит в бесконечный режим и потом снова выбирает арену. Только в памяти, формат сохранения не меняется.
    private readonly Dictionary<string, int> _lastTierByLevel = new();

    /// <summary>
    /// Последняя ступень, выбранная на уровне через <see cref="TrySelectRun"/> с последней замены профиля; 0 — не выбиралась.
    /// Новый профиль (<see cref="ProfileReplacedEventHandler">ProfileReplaced</see>) сбрасывает её вместе с выбором
    /// захода.
    /// </summary>
    public int LastSelectedTier(string levelId) => _lastTierByLevel.GetValueOrDefault(levelId);

    private void ReplaceProfile(HeroProfile profile)
    {
        Profile = profile;
        // Ступени открыты по профилю: выбор от старого профиля к новому не переносится.
        SelectedLevelId = "";
        SelectedTier = 1;
        _lastTierByLevel.Clear();
        EmitSignal(SignalName.ProfileReplaced);
    }

    // Файл не загрузился: начать с нового профиля так, чтобы следующий Save не затёр файл молча.
    // Повреждённый файл откладывается рядом. Файл новее этой сборки не трогается вовсе (ЧЕРНОВИК): он, скорее всего,
    // цел и прочитается обновлённой игрой, поэтому вместо переименования запрещается запись.
    private SessionLoadResult FailLoad(string path, SaveError error, string message)
    {
        string? copyPath = null;
        if (error == SaveError.UnsupportedVersion)
        {
            _blockedSavePath = path;
            GD.PushError($"Session: сохранение {path} не загрузилось ({error}): {message} Файл не тронут, "
                + "начат новый профиль, запись запрещена до новой игры.");
        }
        else
        {
            copyPath = MoveAside(path);
            // Запрет снимается, только если файл действительно отложен: иначе следующий Save затёр бы
            // файл новой версии, который не прочитался со второй попытки (например, из-за прав).
            if (copyPath is not null)
                _blockedSavePath = null;
            GD.PushError(copyPath is null
                ? $"Session: сохранение {path} не загрузилось ({error}): {message} Отложить файл не удалось, начат новый профиль."
                : $"Session: сохранение {path} не загрузилось ({error}): {message} Файл отложен в {copyPath}, начат новый профиль.");
        }

        LastLoad = SessionLoadResult.Failed(error, message, copyPath);
        // Запасной профиль — класса по умолчанию: игрок не выбирал класс, файл просто не прочитался.
        ReplaceProfile(HeroProfile.CreateNew(ProfileRules, Catalog, ProfileRules.DefaultClass));
        EmitSignal(SignalName.LoadFailed, (int)error, message);
        return LastLoad;
    }

    // Переименовывает файл в save.corrupt-<время>[-N].json в той же папке. Возвращает новый путь или null.
    private static string? MoveAside(string path)
    {
        string directory = Path.GetDirectoryName(path) ?? "";
        string fileName = Path.GetFileName(path);
        DateTime now = DateTime.Now;
        try
        {
            for (int attempt = 0; attempt < MaxCorruptCopyAttempts; attempt++)
            {
                string copyPath = Path.Combine(directory, SaveFileNames.CorruptCopyName(fileName, now, attempt));
                if (File.Exists(copyPath))
                    continue;
                // Без замены: занятое имя даёт исключение, а не потерю другой копии.
                File.Move(path, copyPath, overwrite: false);
                return copyPath;
            }

            GD.PushError($"Session: все имена для копии {path} заняты.");
        }
        // ArgumentException — из пути не получилось имя файла.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            GD.PushError($"Session: не удалось отложить {path}: {e.Message}");
        }

        return null;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"Session: не удалось удалить временный файл {path}: {e.Message}");
        }
    }
}
