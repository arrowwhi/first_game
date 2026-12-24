using System;
using System.IO;
using Game.Shared;
using Godot;

namespace Game.Menu;

/// <summary>
/// Настройки игры (PLAN.md, шаг 12): громкость шин звука, режим окна и его размер, вертикальная синхронизация,
/// клавиши действий, галочки отклика на попадание (цифры урона, вспышки, тряска камеры), полосок здоровья врагов и подсказок управления (в бою и в лагере). Хранит значения, применяет их к серверам движка (<see cref="AudioServer"/>,
/// <see cref="DisplayServer"/>, <see cref="InputMap"/>) и читает и пишет файл <c>user://settings.cfg</c>.
/// <para>
/// Статический класс без узла: всё, к чему применяются настройки, и так глобальные серверы движка, а жизненный
/// цикл узла (вход в дерево, выход, кадры) настройкам не нужен. Поэтому третье место автозагрузок остаётся под звук.
/// static class в C# — как класс только со static-членами в C++: экземпляров нет, состояние одно на программу.
/// </para>
/// <para>
/// Файл читается один раз за запуск (<see cref="EnsureLoaded"/>; зовут корни экранов <c>MainMenu</c> и <c>Main</c>),
/// а пишется только по <see cref="Save"/>, который зовёт экран настроек, когда игрок что-то изменил и закрыл экран.
/// Запуск игры файл не создаёт. Повреждённый файл: предупреждение в журнал, значения по умолчанию, файл не трогается
/// до первого изменения игроком. Файл отделён от сохранения профиля и «Новой игрой» не сбрасывается.
/// </para>
/// <para>
/// Привязки клавиш живут в самом <see cref="InputMap"/>: отдельной копии нет. В файл попадают только действия,
/// чья клавиша отличается от записанной в <c>project.godot</c>.
/// </para>
/// </summary>
public static class GameSettings
{
    public const string DefaultFilePath = "user://settings.cfg";

    /// <summary>Версия формата файла. Пишется в раздел <c>[meta]</c>; читатель пока её только проверяет на тип.</summary>
    public const int FileVersion = 1;

    /// <summary>Шины звука из <c>res://default_bus_layout.tres</c>. Звук игры ставит свои плееры на Music и Sfx.</summary>
    public static readonly StringName MasterBus = "Master";
    public static readonly StringName MusicBus = "Music";
    public static readonly StringName SfxBus = "Sfx";

    /// <summary>Размер окна по умолчанию: тот, с которым проект открывает окно (настройки окна в project.godot не заданы).</summary>
    public static readonly Vector2I DefaultWindowSize = new(1152, 648);

    /// <summary>Размеры окна, из которых выбирает игрок. Первый — по умолчанию.</summary>
    public static readonly Vector2I[] WindowSizes =
    {
        DefaultWindowSize,
        new(1280, 720),
        new(1600, 900),
        new(1920, 1080),
    };

    /// <summary>
    /// Действия, которые игрок может переназначить, в порядке показа. Отладочные (<c>toggle_debug_panel</c>)
    /// и встроенные <c>ui_*</c> сюда не входят.
    /// </summary>
    public static readonly StringName[] RebindableActions =
    {
        InputActions.MoveUp,
        InputActions.MoveLeft,
        InputActions.MoveDown,
        InputActions.MoveRight,
        InputActions.Attack,
        InputActions.Block,
        InputActions.SwapWeapon,
        InputActions.Ability1,
        InputActions.Ability2,
        InputActions.Pause,
    };

    // Действия, с клавишами которых новая привязка не должна совпадать: переназначаемые, отладочная панель
    // (она забирает свою клавишу в _Input раньше игры; только в отладочной сборке) и встроенные действия интерфейса «нажать кнопку» и
    // «фокус дальше/назад» (Enter, пробел, Tab): иначе кнопка HUD в фокусе («Дальше» в перерыве) перехватит клавишу
    // игры. Их клавиши читаются из InputMap, а не записаны здесь. Стрелки (ui_left и др.) не запрещены.
    private static readonly StringName[] ConflictActions = BuildConflictActions();

    /// <summary>Путь файла настроек. Проверки подменяют его до первого <see cref="EnsureLoaded"/>, как <c>Session.SavePath</c>.</summary>
    public static string FilePath { get; set; } = DefaultFilePath;

    /// <summary>Файл уже прочитан в этом запуске.</summary>
    public static bool IsLoaded { get; private set; }

    /// <summary>Что пошло не так при последнем чтении; <c>null</c> — всё прочитано или файла нет.</summary>
    public static string? LastLoadError { get; private set; }

    /// <summary>Что пошло не так при последней записи; <c>null</c> — записано.</summary>
    public static string? LastSaveError { get; private set; }

    /// <summary>Громкость общей шины, 0…1 (линейная шкала, не децибелы).</summary>
    public static float MasterVolume { get; private set; } = 1f;

    /// <summary>Громкость музыки, 0…1.</summary>
    public static float MusicVolume { get; private set; } = 1f;

    /// <summary>Громкость звуков, 0…1.</summary>
    public static float SfxVolume { get; private set; } = 1f;

    /// <summary>Полный экран; <c>false</c> — окно размера <see cref="WindowSize"/>.</summary>
    public static bool Fullscreen { get; private set; }

    /// <summary>Размер окна в оконном режиме: один из <see cref="WindowSizes"/>.</summary>
    public static Vector2I WindowSize { get; private set; } = DefaultWindowSize;

    /// <summary>Вертикальная синхронизация.</summary>
    public static bool VSync { get; private set; } = true;

    // Отклик на попадание. Класс их только хранит: применяет корень захода Main (HUD и камера — узлы сцены захода,
    // а фича menu соседние фичи hud и player не знает).

    /// <summary>Показывать цифры урона и лечения.</summary>
    public static bool DamageNumbers { get; private set; } = true;

    /// <summary>Показывать вспышки частиц в точке удара.</summary>
    public static bool HitEffects { get; private set; } = true;

    /// <summary>Трясти камеру при сильных ударах.</summary>
    public static bool CameraShake { get; private set; } = true;

    /// <summary>Показывать полоски здоровья над ранеными врагами. Применяет корень захода Main, как галочки отклика.</summary>
    public static bool EnemyHealthBars { get; private set; } = true;

    /// <summary>
    /// Показывать подсказки управления: в бою (клавиши в начале захода) и в лагере (строки вкладок). Класс только
    /// хранит значение: подсказку в бою включает корень захода Main, лагерные — сам лагерь.
    /// </summary>
    public static bool ControlHints { get; private set; } = true;

    /// <summary>Читает файл, если в этом запуске он ещё не читался. Повторные вызовы ничего не делают.</summary>
    public static void EnsureLoaded()
    {
        if (!IsLoaded)
            Load();
    }

    /// <summary>
    /// Сбрасывает настройки к значениям по умолчанию, читает файл и применяет итог к движку — как при запуске игры.
    /// Нет файла — остаются значения по умолчанию, окно не трогается. Испорченный файл или значение — предупреждение
    /// в журнал и значение по умолчанию; файл при этом не переписывается.
    /// </summary>
    public static void Load()
    {
        IsLoaded = true;
        LastLoadError = null;
        ResetValues();
        ResetBindingsToProject();

        bool fileRead = false;
        string path = ProjectSettings.GlobalizePath(FilePath);
        if (File.Exists(path))
        {
            // using — освобождение в конце блока, как деструктор локального объекта в C++: ConfigFile — объект движка,
            // и отдавать его сборщику мусора .NET незачем (гонка завершения, CLAUDE.md, «Проверено на шаге 7»).
            using var config = new ConfigFile();
            Error error = config.Load(path);
            if (error != Error.Ok)
                Warn($"файл {FilePath} не прочитан ({error}), настройки по умолчанию. Файл не изменён.");
            else
            {
                ReadValues(config);
                fileRead = true;
            }
        }

        ApplyAudio();
        // Без файла окно остаётся таким, каким его открыл движок: размер и положение по умолчанию не навязываем.
        if (fileRead)
            ApplyDisplay();
    }

    /// <summary>
    /// Пишет текущие настройки в файл: сначала во временный рядом, потом заменой, чтобы оборванная запись
    /// не оставила половину файла.
    /// </summary>
    /// <returns><c>true</c> — записано; иначе текст ошибки в <see cref="LastSaveError"/>.</returns>
    public static bool Save()
    {
        using var config = new ConfigFile();
        config.SetValue("meta", "version", FileVersion);
        // Округление до тысячных: float 0,8 в double — 0,800000011920929, в файле это читалось бы хуже.
        config.SetValue("audio", "master", Math.Round(MasterVolume, 3));
        config.SetValue("audio", "music", Math.Round(MusicVolume, 3));
        config.SetValue("audio", "sfx", Math.Round(SfxVolume, 3));
        config.SetValue("display", "fullscreen", Fullscreen);
        config.SetValue("display", "width", WindowSize.X);
        config.SetValue("display", "height", WindowSize.Y);
        config.SetValue("display", "vsync", VSync);
        config.SetValue("game", "damage_numbers", DamageNumbers);
        config.SetValue("game", "hit_effects", HitEffects);
        config.SetValue("game", "camera_shake", CameraShake);
        config.SetValue("game", "enemy_health_bars", EnemyHealthBars);
        config.SetValue("game", "control_hints", ControlHints);
        foreach (StringName action in RebindableActions)
        {
            InputEvent? current = GetBinding(action);
            InputEvent? project = ProjectBinding(action);
            if (current != null && (project == null || !SameInput(current, project)))
                config.SetValue("input", action, EncodeBinding(current));
        }

        string path = ProjectSettings.GlobalizePath(FilePath);
        string temp = path + ".tmp";
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            Error error = config.Save(temp);
            if (error != Error.Ok)
                return FailSave($"не удалось записать {temp}: {error}");
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return FailSave(e.Message);
        }

        LastSaveError = null;
        return true;
    }

    // ---------- Звук ----------

    /// <summary>Громкость шины, 0…1. Неизвестная шина — 1.</summary>
    public static float GetVolume(StringName bus)
    {
        if (bus == MasterBus)
            return MasterVolume;
        if (bus == MusicBus)
            return MusicVolume;
        if (bus == SfxBus)
            return SfxVolume;
        return 1f;
    }

    /// <summary>Ставит громкость шины (0…1, лишнее обрезается) и сразу применяет её.</summary>
    public static void SetVolume(StringName bus, float linear)
    {
        linear = Mathf.Clamp(linear, 0f, 1f);
        if (bus == MasterBus)
            MasterVolume = linear;
        else if (bus == MusicBus)
            MusicVolume = linear;
        else if (bus == SfxBus)
            SfxVolume = linear;
        else
            return;
        ApplyBusVolume(bus, linear);
    }

    // ---------- Экран ----------

    public static void SetFullscreen(bool fullscreen)
    {
        Fullscreen = fullscreen;
        ApplyDisplay();
    }

    /// <summary>Ставит размер окна из <see cref="WindowSizes"/>; другого размера не принимает.</summary>
    public static void SetWindowSize(Vector2I size)
    {
        if (Array.IndexOf(WindowSizes, size) < 0)
            return;
        WindowSize = size;
        ApplyDisplay();
    }

    public static void SetVSync(bool enabled)
    {
        VSync = enabled;
        ApplyDisplay();
    }

    public static void SetDamageNumbers(bool enabled) => DamageNumbers = enabled;

    public static void SetHitEffects(bool enabled) => HitEffects = enabled;

    public static void SetCameraShake(bool enabled) => CameraShake = enabled;

    public static void SetEnemyHealthBars(bool enabled) => EnemyHealthBars = enabled;

    public static void SetControlHints(bool enabled) => ControlHints = enabled;

    // ---------- Клавиши ----------

    /// <summary>Первая привязка действия в <see cref="InputMap"/>; <c>null</c> — действия нет или оно без клавиши.</summary>
    public static InputEvent? GetBinding(StringName action) => InputHints.BindingOf(action);

    /// <summary>
    /// Переводит нажатие игрока в привязку: клавиша — по физическому положению (как в project.godot), кнопка мыши —
    /// по номеру, обе для всех устройств (<c>device = -1</c>). Колесо мыши, отпускание и повтор зажатой клавиши
    /// привязкой не считаются: <c>null</c>.
    /// </summary>
    public static InputEvent? CreateBinding(InputEvent pressed)
    {
        switch (pressed)
        {
            case InputEventKey { Pressed: true, Echo: false } key:
                Key physical = key.PhysicalKeycode;
                if (physical == Key.None && key.Keycode == Key.None)
                    return null;
                // Клавиша без физического кода (такие шлют некоторые синтетические события) — по коду символа.
                return physical != Key.None
                    ? new InputEventKey { PhysicalKeycode = physical, Device = -1 }
                    : new InputEventKey { Keycode = key.Keycode, Device = -1 };
            case InputEventMouseButton { Pressed: true } mouse when !IsWheel(mouse.ButtonIndex):
                return new InputEventMouseButton { ButtonIndex = mouse.ButtonIndex, Device = -1 };
            default:
                return null;
        }
    }

    /// <summary>
    /// Действие, у которого уже есть такая клавиша (кроме самого <paramref name="action"/>); <c>null</c> — свободна.
    /// Проверяются переназначаемые действия, отладочная панель и действия интерфейса ui_accept, ui_focus_next,
    /// ui_focus_prev.
    /// </summary>
    public static StringName? FindConflict(StringName action, InputEvent binding)
    {
        foreach (StringName other in ConflictActions)
        {
            if (other == action || !InputMap.HasAction(other))
                continue;
            foreach (InputEvent existing in InputMap.ActionGetEvents(other))
            {
                if (SameInput(existing, binding))
                    return other;
            }
        }
        return null;
    }

    /// <summary>Заменяет все клавиши действия одной. Проверку дублей делает вызывающий (<see cref="FindConflict"/>).</summary>
    public static void SetBinding(StringName action, InputEvent binding)
    {
        if (!InputMap.HasAction(action))
            return;
        InputMap.ActionEraseEvents(action);
        InputMap.ActionAddEvent(action, binding);
    }

    /// <summary>Возвращает переназначаемым действиям клавиши из project.godot.</summary>
    public static void ResetBindings() => ResetBindingsToProject();

    /// <summary>Одна и та же клавиша или кнопка мыши: модификаторы и устройство не учитываются.</summary>
    public static bool SameInput(InputEvent a, InputEvent b)
    {
        return (a, b) switch
        {
            (InputEventKey ka, InputEventKey kb) => KeyId(ka) == KeyId(kb),
            (InputEventMouseButton ma, InputEventMouseButton mb) => ma.ButtonIndex == mb.ButtonIndex,
            _ => false,
        };
    }

    // ---------- Внутреннее ----------

    private static StringName[] BuildConflictActions()
    {
        // В собранном приложении отладочной панели нет (её убирает Main), и её клавиши F3 и ` свободны:
        // игроку можно их назначить. OS.IsDebugBuild() — проверка во время выполнения, не #ifdef NDEBUG в C++.
        bool withDebugPanel = OS.IsDebugBuild();
        var list = new StringName[RebindableActions.Length + (withDebugPanel ? 4 : 3)];
        RebindableActions.CopyTo(list, 0);
        if (withDebugPanel)
            list[^4] = InputActions.ToggleDebugPanel;
        list[^3] = InputActions.UiAccept;
        list[^2] = InputActions.UiFocusNext;
        list[^1] = InputActions.UiFocusPrev;
        return list;
    }

    private static void ResetValues()
    {
        MasterVolume = 1f;
        MusicVolume = 1f;
        SfxVolume = 1f;
        Fullscreen = false;
        WindowSize = DefaultWindowSize;
        VSync = true;
        DamageNumbers = true;
        HitEffects = true;
        CameraShake = true;
        EnemyHealthBars = true;
        ControlHints = true;
    }

    // Привязки из project.godot: InputMap заполняется ими при запуске, но после переназначения их там уже нет.
    // ProjectSettings хранит исходник: словарь { "deadzone", "events" } на действие.
    private static void ResetBindingsToProject()
    {
        foreach (StringName action in RebindableActions)
        {
            if (!InputMap.HasAction(action))
                continue;
            InputMap.ActionEraseEvents(action);
            foreach (InputEvent e in ProjectEvents(action))
                InputMap.ActionAddEvent(action, e);
        }
    }

    private static Godot.Collections.Array<InputEvent> ProjectEvents(StringName action)
    {
        var result = new Godot.Collections.Array<InputEvent>();
        Variant setting = ProjectSettings.GetSetting("input/" + action);
        if (setting.VariantType != Variant.Type.Dictionary)
            return result;
        var dict = setting.AsGodotDictionary();
        if (!dict.TryGetValue("events", out Variant events) || events.VariantType != Variant.Type.Array)
            return result;
        foreach (Variant item in events.AsGodotArray())
        {
            if (item.AsGodotObject() is InputEvent e)
                result.Add(e);
        }
        return result;
    }

    private static InputEvent? ProjectBinding(StringName action)
    {
        var events = ProjectEvents(action);
        return events.Count > 0 ? events[0] : null;
    }

    private static void ReadValues(ConfigFile config)
    {
        if (config.HasSectionKey("meta", "version") && config.GetValue("meta", "version").VariantType != Variant.Type.Int)
            Warn("поле version не число, файл читается как версия 1.");

        MasterVolume = ReadVolume(config, "master");
        MusicVolume = ReadVolume(config, "music");
        SfxVolume = ReadVolume(config, "sfx");
        Fullscreen = ReadBool(config, "display", "fullscreen", false);
        VSync = ReadBool(config, "display", "vsync", true);
        DamageNumbers = ReadBool(config, "game", "damage_numbers", true);
        HitEffects = ReadBool(config, "game", "hit_effects", true);
        CameraShake = ReadBool(config, "game", "camera_shake", true);
        EnemyHealthBars = ReadBool(config, "game", "enemy_health_bars", true);
        ControlHints = ReadBool(config, "game", "control_hints", true);

        if (config.HasSectionKey("display", "width") || config.HasSectionKey("display", "height"))
        {
            var size = new Vector2I(ReadInt(config, "display", "width"), ReadInt(config, "display", "height"));
            if (Array.IndexOf(WindowSizes, size) >= 0)
                WindowSize = size;
            else
                Warn($"размер окна {size.X}×{size.Y} не из списка, взят {DefaultWindowSize.X}×{DefaultWindowSize.Y}.");
        }

        if (config.HasSection("input"))
            ReadBindings(config);
    }

    // Сначала ставятся все привязки из файла, потом проверяются дубли: по одной проверять нельзя, иначе обмен
    // клавишами (вверх — S, вниз — W) споткнулся бы о ещё не заменённую клавишу по умолчанию.
    private static void ReadBindings(ConfigFile config)
    {
        var loaded = new System.Collections.Generic.List<StringName>();
        foreach (string key in config.GetSectionKeys("input"))
        {
            var action = new StringName(key);
            if (Array.IndexOf(RebindableActions, action) < 0)
            {
                Warn($"действие {key} нельзя переназначить, строка пропущена.");
                continue;
            }
            Variant value = config.GetValue("input", key);
            InputEvent? binding = value.VariantType == Variant.Type.String ? DecodeBinding(value.AsString()) : null;
            if (binding == null)
            {
                Warn($"клавиша действия {key} не распознана, оставлена клавиша по умолчанию.");
                continue;
            }
            SetBinding(action, binding);
            loaded.Add(action);
        }

        foreach (StringName action in loaded)
        {
            if (GetBinding(action) is { } binding && FindConflict(action, binding) is { } other)
            {
                Warn($"клавиша действия {action} совпадает с клавишей {other}: все клавиши по умолчанию.");
                ResetBindingsToProject();
                return;
            }
        }
    }

    private static float ReadVolume(ConfigFile config, string key)
    {
        if (!config.HasSectionKey("audio", key))
            return 1f;
        Variant value = config.GetValue("audio", key);
        if (value.VariantType is Variant.Type.Float or Variant.Type.Int)
            return Mathf.Clamp((float)value.AsDouble(), 0f, 1f);
        Warn($"громкость {key} не число, взята 100 %.");
        return 1f;
    }

    private static bool ReadBool(ConfigFile config, string section, string key, bool fallback)
    {
        if (!config.HasSectionKey(section, key))
            return fallback;
        Variant value = config.GetValue(section, key);
        if (value.VariantType == Variant.Type.Bool)
            return value.AsBool();
        Warn($"{section}/{key} не true или false, взято {fallback}.");
        return fallback;
    }

    private static int ReadInt(ConfigFile config, string section, string key)
    {
        Variant value = config.GetValue(section, key, 0);
        return value.VariantType == Variant.Type.Int ? value.AsInt32() : 0;
    }

    // Привязка в файле — строка: «key:<физический код>», «keycode:<код символа>» или «mouse:<номер кнопки>».
    // Строка, а не объект InputEvent целиком: читать проще, а испорченное значение не создаёт объектов движка.
    private static string EncodeBinding(InputEvent binding) => binding switch
    {
        InputEventKey { PhysicalKeycode: not Key.None } key => $"key:{(long)key.PhysicalKeycode}",
        InputEventKey key => $"keycode:{(long)key.Keycode}",
        InputEventMouseButton mouse => $"mouse:{(long)mouse.ButtonIndex}",
        _ => "",
    };

    private static InputEvent? DecodeBinding(string text)
    {
        int colon = text.IndexOf(':');
        if (colon <= 0 || !long.TryParse(text[(colon + 1)..], out long code) || code <= 0)
            return null;
        return text[..colon] switch
        {
            "key" => new InputEventKey { PhysicalKeycode = (Key)code, Device = -1 },
            "keycode" => new InputEventKey { Keycode = (Key)code, Device = -1 },
            "mouse" when code <= (long)MouseButton.Xbutton2 && !IsWheel((MouseButton)code)
                => new InputEventMouseButton { ButtonIndex = (MouseButton)code, Device = -1 },
            _ => null,
        };
    }

    private static bool IsWheel(MouseButton button) =>
        button is MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight;

    // Клавиша без физического кода сравнивается по коду символа. Числа у обоих видов кода общие (Key), поэтому
    // физический Enter совпадает с Enter по коду символа, как он записан у встроенного ui_accept.
    private static long KeyId(InputEventKey key) =>
        key.PhysicalKeycode != Key.None ? (long)key.PhysicalKeycode : (long)key.Keycode;

    private static void ApplyAudio()
    {
        ApplyBusVolume(MasterBus, MasterVolume);
        ApplyBusVolume(MusicBus, MusicVolume);
        ApplyBusVolume(SfxBus, SfxVolume);
    }

    // Ползунок линейный (0–100 %), а шина — в децибелах: LinearToDb(0,5) ≈ −6 дБ. Ноль — заглушить шину:
    // LinearToDb(0) — минус бесконечность.
    private static void ApplyBusVolume(StringName bus, float linear)
    {
        int index = AudioServer.GetBusIndex(bus);
        if (index < 0)
        {
            Warn($"шины {bus} нет в раскладке звука (res://default_bus_layout.tres).");
            return;
        }
        AudioServer.SetBusMute(index, linear <= 0f);
        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(Mathf.Max(linear, 0.0001f)));
    }

    // Окно без экрана (--headless) не меняется: у DisplayServer без окна нечего переключать.
    private static void ApplyDisplay()
    {
        if (DisplayServer.GetName() == "headless")
            return;

        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);

        if (Fullscreen)
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
            return;
        }

        if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Windowed)
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);

        // Окно не больше рабочей области экрана и по центру неё.
        int screen = DisplayServer.WindowGetCurrentScreen();
        Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
        var size = new Vector2I(Math.Min(WindowSize.X, usable.Size.X), Math.Min(WindowSize.Y, usable.Size.Y));
        DisplayServer.WindowSetSize(size);
        DisplayServer.WindowSetPosition(usable.Position + (usable.Size - size) / 2);
    }

    private static bool FailSave(string message)
    {
        LastSaveError = message;
        GD.PushWarning($"GameSettings: настройки не записаны: {message}");
        return false;
    }

    private static void Warn(string message)
    {
        LastLoadError = message;
        GD.PushWarning($"GameSettings: {message}");
    }
}
