using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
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

    // Сколько номеров перебирать для копии повреждённого файла, если имена с той же секундой уже заняты.
    private const int MaxCorruptCopyAttempts = 100;

    [Export] private ProfileRulesDef _profileRules = null!;
    [Export] private ItemDatabaseDef _itemDatabase = null!;

    /// <summary>Сохранение профиля прошло успешно.</summary>
    [Signal] public delegate void SavedEventHandler();

    /// <summary>Сохранить не удалось; старый файл не тронут. Аргумент — текст ошибки.</summary>
    [Signal] public delegate void SaveFailedEventHandler(string message);

    /// <summary>
    /// Файл сохранения не загрузился: он отложен рядом, взят новый профиль. Аргументы — число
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

    /// <summary>Справочник баз и бонусов предметов для загрузки. Не <c>null</c> после <c>_Ready</c>.</summary>
    public IItemCatalog Catalog { get; private set; } = null!;

    /// <summary>Id уровня следующего захода; пусто, пока не выбран (<see cref="TrySelectRun"/>). Заход его пока не читает.</summary>
    public string SelectedLevelId { get; private set; } = "";

    /// <summary>Ступень сложности следующего захода, по умолчанию 1. Заход её пока не читает.</summary>
    public int SelectedTier { get; private set; } = 1;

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

    // GlobalizePath переводит user:// и res:// в путь системы; абсолютный путь возвращает как есть.
    private string GlobalSavePath => ProjectSettings.GlobalizePath(SavePath);

    /// <summary>Ресурсы для экземпляра, созданного кодом. Вызывать до добавления в дерево.</summary>
    public void Setup(ProfileRulesDef profileRules, ItemDatabaseDef itemDatabase)
    {
        _profileRules = profileRules;
        _itemDatabase = itemDatabase;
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
            NewGame();
    }

    /// <summary>
    /// Новый профиль: уровень 1, пусто, открыта ступень 1. Выбор захода сбрасывается. На диск не пишет:
    /// файл появится при первом <see cref="Save"/>.
    /// </summary>
    public void NewGame() => ReplaceProfile(new HeroProfile(ProfileRules));

    /// <summary>
    /// Читает профиль из файла.
    /// <list type="bullet">
    /// <item>Удалось — профиль заменён, предупреждения в итоге и в <see cref="LastLoadWarnings"/>.</item>
    /// <item>Файла нет — ничего не меняется, <see cref="SessionLoadResult.FileMissing"/>.</item>
    /// <item>Файл не загрузился (не читается, повреждён, новее этой сборки, нет поля, неверные значения) — файл
    /// отложен рядом под именем <c>save.corrupt-&lt;время&gt;.json</c>, взят новый профиль, приходит
    /// <see cref="LoadFailedEventHandler">LoadFailed</see>.</item>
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
        ReplaceProfile(restored.Value);
        return LastLoad;
    }

    /// <summary>
    /// Записывает профиль в файл. Сначала во временный <c>save.json.tmp</c> в той же папке, затем заменой.
    /// При сбое старый файл остаётся каким был, ошибка — в <see cref="LastSaveError"/> и сигнале SaveFailed.
    /// </summary>
    /// <returns><c>true</c> — записано.</returns>
    public bool Save()
    {
        string path = GlobalSavePath;
        string tempPath = Path.Combine(Path.GetDirectoryName(path) ?? "", SaveFileNames.TempName(Path.GetFileName(path)));
        try
        {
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
            TryDelete(tempPath);
            LastSaveError = $"Не удалось сохранить {path}: {e.Message}";
            GD.PushError($"Session: {LastSaveError}");
            EmitSignal(SignalName.SaveFailed, LastSaveError);
            return false;
        }

        LastSaveError = null;
        EmitSignal(SignalName.Saved);
        return true;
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
        return true;
    }

    private void ReplaceProfile(HeroProfile profile)
    {
        Profile = profile;
        // Ступени открыты по профилю: выбор от старого профиля к новому не переносится.
        SelectedLevelId = "";
        SelectedTier = 1;
        EmitSignal(SignalName.ProfileReplaced);
    }

    // Файл не загрузился: отложить его рядом, чтобы следующий Save не затёр его молча, и начать с нового профиля.
    private SessionLoadResult FailLoad(string path, SaveError error, string message)
    {
        string? copyPath = MoveAside(path);
        GD.PushError(copyPath is null
            ? $"Session: сохранение {path} не загрузилось ({error}): {message} Отложить файл не удалось, начат новый профиль."
            : $"Session: сохранение {path} не загрузилось ({error}): {message} Файл отложен в {copyPath}, начат новый профиль.");

        LastLoad = SessionLoadResult.Failed(error, message, copyPath);
        ReplaceProfile(new HeroProfile(ProfileRules));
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
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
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
