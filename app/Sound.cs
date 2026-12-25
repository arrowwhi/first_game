using System;
using System.Collections.Generic;
using Game.Menu;
using Game.Shared;
using Godot;

namespace Game.App;

/// <summary>
/// Автозагрузка звука (PLAN.md, шаг 12; CLAUDE.md, «Автозагрузки»): проигрывает звуки событий и фоновую музыку
/// из набора <see cref="SoundBankDef"/> (<c>data/audio/sound_bank.tres</c>). Игровой логики здесь нет: когда что
/// звучит, решают те, кто знает о событии, а здесь только пулы плееров, пределы и смена музыки.
/// <para>
/// Кто просит звук. Корни экранов (<c>Main</c>, <c>CampScreen</c>, <c>MainMenu</c>) читают автозагрузку сами
/// (правило 6 зависимостей). Слушатель боя захода (<c>RunSounds</c>) получает её от <c>Main</c> как
/// <see cref="ISoundSink"/>. Щелчок и наведение кнопок, пример громкости ползунка «Звуки» автозагрузка слушает
/// сама: цепляется к каждой кнопке (<see cref="BaseButton"/>), которая входит в дерево (<c>SceneTree.NodeAdded</c>).
/// Игровые узлы к ней не обращаются.
/// </para>
/// <para>
/// Пулы. Звуки интерфейса (<see cref="Play"/>) — плееры <see cref="AudioStreamPlayer"/>, работают и на паузе.
/// Звуки мира (<see cref="PlayAt"/>) — <see cref="AudioStreamPlayer3D"/> в мировых координатах: слушатель — текущая
/// камера окна, панораму считает движок; на паузе дерева они стоят (паузу ставит движок: плееры Pausable). Затухания
/// с расстоянием нет: камера высоко, и всё, что видно на экране, должно звучать ровно. Оба пула на шине <c>Sfx</c>.
/// </para>
/// <para>
/// Пределы. У каждого звука набора — сколько его копий звучит одновременно (<see cref="SoundDef.MaxPolyphony"/>) и
/// наименьший промежуток между повторами (<see cref="SoundDef.MinInterval"/>). Лишний запрос отбрасывается
/// (<see cref="DroppedEventHandler">Dropped</see>), чужих плееров не занимает. Неизвестный Id — одно предупреждение
/// на Id и тоже Dropped.
/// </para>
/// <para>
/// Музыка — два плеера на шине <c>Music</c>: новый трек нарастает, прежний затихает (<see cref="PlayMusic"/>).
/// Тот же трек повторно не перезапускается. На паузе дерева музыка плавно становится тише и возвращается после неё;
/// громкость шин не трогается, ими владеют настройки.
/// </para>
/// Зарегистрирована сценой <c>app/sound.tscn</c>: набор приходит через <c>[Export]</c>. Третья автозагрузка, после
/// <c>Session</c> и <c>SceneRouter</c>: корень дерева удаляет детей с конца, поэтому она уходит раньше них.
/// </summary>
public partial class Sound : Node, ISoundSink
{
    /// <summary>Путь узла автозагрузки в дереве: автозагрузки — дети корня с именем из <c>project.godot</c>.</summary>
    public const string AutoloadPath = "/root/Sound";

    /// <summary>
    /// Метаданные ползунка (<see cref="Slider"/>): при отпускании, если значение изменилось, звучит пример
    /// <see cref="SoundIds.UiClick"/>. Стоит у ползунка «Звуки» в <c>settings_screen.tscn</c>.
    /// </summary>
    public const string PreviewMeta = "sound_preview";

    /// <summary>Метаданные кнопки: щелчок и наведение для неё не звучат.</summary>
    public const string NoUiSoundMeta = "no_ui_sound";

    // Выход из игры: самое долгое ожидание, пока поток звука уберёт остановленные звуки, мс, и шаг опроса, мкс.
    private const int ExitDrainMaxMsec = 300;
    private const int ExitDrainStepUsec = 500;
    // Плеер, остановленный раньше выхода не больше чем на столько, мс, мог ещё не уйти с аудиосервера:
    // HasStreamPlayback у него уже false, а его звук снимается только на ближайшем шаге смешивания.
    private const int ExitRecentStopMsec = 1000;
    // Внутренний буфер аудиосервера Godot, кадров: один шаг смешивания (AudioServer::init, buffer_size = 512).
    private const int ServerMixBufferFrames = 512;

    /// <summary>Звук начал играть (или сменилась музыка). Для проверок скриптом.</summary>
    [Signal] public delegate void PlayedEventHandler(StringName id);

    /// <summary>Запрос отброшен: нет в наборе, предел одновременных, слишком частый повтор, пул занят. Для проверок.</summary>
    [Signal] public delegate void DroppedEventHandler(StringName id);

    [Export] private SoundBankDef _bank = null!;

    /// <summary>Сколько звуков интерфейса может звучать одновременно, всех вместе.</summary>
    [Export] private int _uiVoices = 8;

    /// <summary>Сколько звуков мира может звучать одновременно, всех вместе.</summary>
    [Export] private int _worldVoices = 24;

    /// <summary>Сила панорамы звуков мира: 0 — по центру, 1 — полностью в сторону источника.</summary>
    [Export] private float _panningStrength = 0.5f;

    /// <summary>Время перекрёстного затухания при смене музыки, с.</summary>
    [Export] private float _musicFadeTime = 1f;

    /// <summary>Насколько тише музыка на паузе, дБ (отрицательное число).</summary>
    [Export] private float _pausedMusicDb = -8f;

    /// <summary>За сколько секунд музыка становится тише на паузе и возвращается после неё.</summary>
    [Export] private float _pauseDuckTime = 0.3f;

    // Состояние одного звука набора: когда звучал последний раз (для MinInterval).
    private sealed class Entry
    {
        public Entry(SoundDef def)
        {
            Def = def;
        }

        public SoundDef Def { get; }
        public bool HasPlayed;
        public ulong LastPlayMsec;
    }

    // Dictionary — как std::unordered_map; StringName сравнивается по значению (интернированная строка).
    private readonly Dictionary<StringName, Entry> _sounds = new();
    private readonly Dictionary<StringName, SoundDef> _music = new();
    // Id, о которых уже предупредили: одно предупреждение на Id, а не на каждый запрос.
    private readonly HashSet<StringName> _warned = new();
    private readonly Random _rng = new();

    // Пулы: плеер, Id звука в нём и кадр, в котором он запущен. Массивы фиксированной длины, как std::vector после resize.
    private AudioStreamPlayer[] _ui = Array.Empty<AudioStreamPlayer>();
    private StringName?[] _uiIds = Array.Empty<StringName?>();
    private ulong[] _uiFrames = Array.Empty<ulong>();
    private AudioStreamPlayer3D[] _world = Array.Empty<AudioStreamPlayer3D>();
    private StringName?[] _worldIds = Array.Empty<StringName?>();
    private ulong[] _worldFrames = Array.Empty<ulong>();
    // Плеер мира занят своим звуком: от Play до сигнала Finished. Playing для этого не годится: на паузе дерева
    // движок ставит плееру StreamPaused, и Playing становится false (проверено), хотя звук ещё не доигран; новый
    // звук на паузе оборвал бы приостановленный.
    private bool[] _worldActive = Array.Empty<bool>();

    // Музыка: два плеера; у каждого громкость трека, текущая доля (0–1, линейно) и куда она идёт.
    private readonly AudioStreamPlayer[] _musicPlayers = new AudioStreamPlayer[2];
    private readonly float[] _musicBaseDb = new float[2];
    private readonly float[] _musicGain = new float[2];
    private readonly float[] _musicTarget = new float[2];
    private int _musicActive;
    private StringName? _currentMusic;
    private float _duckDb;

    // Когда автозагрузка последний раз остановила звучавший плеер (Time.GetTicksUsec); false — ещё ни разу.
    private bool _stoppedAny;
    private ulong _lastStopUsec;

    /// <summary>Id текущего фонового трека; пусто — музыки нет.</summary>
    public StringName CurrentMusic => _currentMusic ?? new StringName();

    /// <summary>Насколько сейчас приглушена музыка паузой, дБ: 0 вне паузы. Для проверок.</summary>
    public float MusicDuckDb => _duckDb;

    /// <summary>Громкость плеера текущего трека, дБ (с затуханием и паузой). Для проверок.</summary>
    public float MusicVolumeDb => _musicPlayers[_musicActive]?.VolumeDb ?? -80f;

    /// <summary>Сколько плееров звучит сейчас с этим Id. Для проверок.</summary>
    public int ActiveVoices(StringName id) => CountVoices(id);

    public override void _Ready()
    {
        // Щелчки меню паузы и музыка нужны и на паузе: сама автозагрузка не останавливается, стоят только плееры мира.
        ProcessMode = ProcessModeEnum.Always;

        BuildBank();
        CreatePlayers();

        // Кнопки, которые уже в дереве (обычно их нет: автозагрузки входят раньше стартовой сцены), и все будущие.
        HookTree(GetTree().Root);
        GetTree().NodeAdded += OnNodeAdded;
    }

    public override void _ExitTree()
    {
        // Дерево живёт дольше автозагрузки: подписку на него снимаем сами.
        GetTree().NodeAdded -= OnNodeAdded;

        // Автозагрузка уходит из дерева только при выходе из игры. Плеер, вышедший из дерева, свой звук только
        // ставит на паузу и снимает его с аудиосервера лишь при удалении, а снятый звук уходит из списка сервера
        // на следующем шаге смешивания в потоке звука. Удаление автозагрузки идёт перед самым закрытием аудиосервера:
        // шаг смешивания может не успеть, и звук с его файлом останутся неосвобождёнными («ObjectDB instances were
        // leaked», «resources still in use»; проверено на меню с музыкой). Поэтому все плееры останавливаются здесь
        // (Stop работает и вне дерева), и главный поток ждёт шага смешивания после Stop. Ждать нужно, если звучал
        // хоть один плеер или недавно остановлен звучавший (конец затухания музыки, смена трека): его звук мог ещё
        // остаться на сервере. Если звука не было, выход не ждёт.
        bool hadPlayback = false;
        foreach (Node child in GetChildren())
        {
            if (child is AudioStreamPlayer player)
            {
                hadPlayback |= player.HasStreamPlayback();
                player.Stop();
            }
            else if (child is AudioStreamPlayer3D player3D)
            {
                hadPlayback |= player3D.HasStreamPlayback();
                player3D.Stop();
            }
        }
        bool recentStop = _stoppedAny && Time.GetTicksUsec() - _lastStopUsec < ExitRecentStopMsec * 1000UL;
        if (hadPlayback || recentStop)
            WaitForMixAfterStop();
    }

    // Останавливает плеер музыки во время игры и, если он звучал, запоминает время: см. ExitRecentStopMsec.
    private void StopMusicPlayer(AudioStreamPlayer player)
    {
        if (player.HasStreamPlayback())
        {
            _stoppedAny = true;
            _lastStopUsec = Time.GetTicksUsec();
        }
        player.Stop();
    }

    // Ждёт, пока аудиосервер не сделает шаг смешивания после остановки плееров: на этом шаге он убирает остановленные
    // звуки из своего списка. Шаг (_mix_step) идёт внутри вызова драйвера (_driver_process), когда кончился остаток
    // прошлого шага; остатка не больше одного буфера сервера, 512 кадров. Значит, шаг точно был, когда вызовы драйвера,
    // начавшиеся после Stop, запросили больше 512 кадров. Свежее время смешивания одно этого не гарантирует: вызов
    // короче буфера (WASAPI с периодом 480 кадров, малая audio/driver/output_latency) может уйти на остаток.
    // Как считается. Драйвер отмечает время в начале каждого вызова; AudioServer.GetTimeSinceLastMix растёт, пока
    // нового вызова нет, и падает, когда он начался, — так виден каждый новый вызов. Его длину в кадрах даёт
    // GetTimeToNextMix: оно равно «длина вызова − время с его начала». Оба чтения берут замок драйвера, а драйвер
    // держит его весь вызов, поэтому увиденный вызов уже закончен. Ошибки идут только в сторону недосчёта (вызов
    // между двумя опросами пропущен, длина чуть занижена), то есть ждём дольше, но не меньше нужного.
    // Фиксированная пауза не годится: драйвер Dummy (без окна и в оконных проверках) делает вызов в 4096 кадров раз
    // в ~0,1 с, под нагрузкой реже, и прежних 100 мс не хватало. С Dummy ждать приходится до его следующего вызова,
    // в среднем ~50 мс; с CoreAudio по умолчанию (вызовы по 512 кадров) — два вызова, ~20 мс. Предел ExitDrainMaxMsec —
    // если поток звука стоит, выход не зависает.
    private static void WaitForMixAfterStop()
    {
        ulong stopUsec = Time.GetTicksUsec();
        double mixRate = AudioServer.GetMixRate();
        double prevSinceMix = AudioServer.GetTimeSinceLastMix();
        double frames = 0;
        int calls = 0;
        while (true)
        {
            double waitedMsec = (Time.GetTicksUsec() - stopUsec) / 1000.0;
            bool mixed = frames > ServerMixBufferFrames;
            if (mixed || waitedMsec >= ExitDrainMaxMsec)
            {
                // Только с --verbose: время выхода видно в журнале, без него журнал не засоряется.
                // $"…{x:F1}…" — интерполированная строка, как std::format("…{:.1f}…", x) в C++.
                if (OS.IsStdOutVerbose())
                    GD.Print($"Sound: выход, ждали смешивания {waitedMsec:F1} мс, вызовов драйвера {calls}, " +
                             $"кадров {frames:F0}, {(mixed ? "дождались" : "предел")}");
                return;
            }
            OS.DelayUsec(ExitDrainStepUsec);

            // Время с начала вызова, остаток вызова и снова время: если второе чтение не меньше первого, между ними
            // нового вызова не было, и остаток относится к тому же вызову.
            double sinceMix = AudioServer.GetTimeSinceLastMix();
            double toNextMix = AudioServer.GetTimeToNextMix();
            double sinceMixAgain = AudioServer.GetTimeSinceLastMix();
            if (sinceMix < prevSinceMix)
            {
                calls++;
                if (sinceMixAgain >= sinceMix)
                    frames += (toNextMix + sinceMix) * mixRate;
            }
            prevSinceMix = sinceMixAgain;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool paused = GetTree().Paused;

        // Музыка на паузе плавно тише, после паузы так же возвращается.
        float duckTarget = paused ? _pausedMusicDb : 0f;
        float duckStep = _pauseDuckTime > 0f ? Mathf.Abs(_pausedMusicDb) * dt / _pauseDuckTime : float.MaxValue;
        _duckDb = Mathf.MoveToward(_duckDb, duckTarget, duckStep);

        float fadeStep = _musicFadeTime > 0f ? dt / _musicFadeTime : 1f;
        for (int i = 0; i < _musicPlayers.Length; i++)
        {
            _musicGain[i] = Mathf.MoveToward(_musicGain[i], _musicTarget[i], fadeStep);
            if (_musicGain[i] <= 0f && _musicTarget[i] <= 0f && _musicPlayers[i].Playing)
                StopMusicPlayer(_musicPlayers[i]);
        }
        ApplyMusicVolumes();
    }

    // ---------- Звуки ----------

    /// <summary>Звук интерфейса: без места, играет и на паузе.</summary>
    public void Play(StringName id) => Request(id, null);

    /// <summary>Звук мира в мировой точке <paramref name="position"/>; на паузе дерева стоит вместе с миром.</summary>
    public void PlayAt(StringName id, Vector3 position) => Request(id, position);

    // Vector3? — значение «может не быть», как std::optional<Vector3> в C++: null — звук интерфейса.
    private void Request(StringName id, Vector3? position)
    {
        if (!_sounds.TryGetValue(id, out Entry? entry) || entry.Def.Streams.Count == 0)
        {
            Warn(id, $"Sound: звука {id} нет в наборе {_bank?.Id}, запрос пропущен.");
            EmitSignalDropped(id);
            return;
        }

        SoundDef def = entry.Def;
        ulong now = Time.GetTicksMsec();
        if (entry.HasPlayed && now - entry.LastPlayMsec < (ulong)(def.MinInterval * 1000f))
        {
            EmitSignalDropped(id);
            return;
        }
        if (CountVoices(id) >= def.MaxPolyphony)
        {
            EmitSignalDropped(id);
            return;
        }

        int slot = position is null ? FreeUiSlot() : FreeWorldSlot();
        if (slot < 0)
        {
            EmitSignalDropped(id);
            return;
        }

        AudioStream stream = def.Streams[_rng.Next(def.Streams.Count)];
        float pitch = 1f + def.PitchJitter * ((float)_rng.NextDouble() * 2f - 1f);
        ulong frame = Engine.GetProcessFrames();
        if (position is Vector3 at)
        {
            AudioStreamPlayer3D player = _world[slot];
            player.Stream = stream;
            player.VolumeDb = def.VolumeDb;
            player.PitchScale = Mathf.Max(pitch, 0.01f);
            player.GlobalPosition = at;
            player.Play();
            // Звук мира, запрошенный на паузе, ждёт её конца вместе с остальными: остальным плеерам мира паузу
            // ставит и снимает сам движок (Pausable, уведомления PAUSED и UNPAUSED).
            player.StreamPaused = GetTree().Paused;
            _worldActive[slot] = true;
            _worldIds[slot] = id;
            _worldFrames[slot] = frame;
        }
        else
        {
            AudioStreamPlayer player = _ui[slot];
            player.Stream = stream;
            player.VolumeDb = def.VolumeDb;
            player.PitchScale = Mathf.Max(pitch, 0.01f);
            player.Play();
            _uiIds[slot] = id;
            _uiFrames[slot] = frame;
        }

        entry.HasPlayed = true;
        entry.LastPlayMsec = now;
        EmitSignalPlayed(id);
    }

    // Плеер занят, если звучит или запущен в этом кадре (Playing может стать true не сразу после Play).
    private static bool IsBusy(bool playing, ulong startedFrame) =>
        playing || (startedFrame != 0 && startedFrame == Engine.GetProcessFrames());

    private int CountVoices(StringName id)
    {
        int count = 0;
        for (int i = 0; i < _ui.Length; i++)
        {
            if (_uiIds[i] == id && IsBusy(_ui[i].Playing, _uiFrames[i]))
                count++;
        }
        for (int i = 0; i < _world.Length; i++)
        {
            if (_worldIds[i] == id && IsWorldBusy(i))
                count++;
        }
        return count;
    }

    private bool IsWorldBusy(int i) => _worldActive[i] || IsBusy(false, _worldFrames[i]);

    // Первый свободный плеер пула, −1 — все заняты.
    private int FreeUiSlot()
    {
        for (int i = 0; i < _ui.Length; i++)
        {
            if (!IsBusy(_ui[i].Playing, _uiFrames[i]))
                return i;
        }
        return -1;
    }

    private int FreeWorldSlot()
    {
        for (int i = 0; i < _world.Length; i++)
        {
            if (!IsWorldBusy(i))
                return i;
        }
        return -1;
    }

    // ---------- Музыка ----------

    /// <summary>
    /// Включает фоновый трек <paramref name="id"/> (<see cref="SoundIds"/>): он нарастает, прежний затихает за
    /// время перекрёстного затухания. Тот же трек, что играет сейчас, не перезапускается.
    /// </summary>
    public void PlayMusic(StringName id)
    {
        if (_currentMusic != null && _currentMusic == id)
            return;
        if (!_music.TryGetValue(id, out SoundDef? def) || def.Streams.Count == 0)
        {
            Warn(id, $"Sound: музыки {id} нет в наборе {_bank?.Id}, запрос пропущен.");
            EmitSignalDropped(id);
            return;
        }

        // Прежний трек затихает на своём плеере, новый начинается на другом с нуля.
        _musicTarget[_musicActive] = 0f;
        int next = 1 - _musicActive;
        AudioStreamPlayer player = _musicPlayers[next];
        StopMusicPlayer(player);
        player.Stream = def.Streams[0];
        _musicBaseDb[next] = def.VolumeDb;
        _musicGain[next] = 0f;
        _musicTarget[next] = 1f;
        _musicActive = next;
        _currentMusic = id;
        ApplyMusicVolumes();
        player.Play();
        EmitSignalPlayed(id);
    }

    /// <summary>Плавно останавливает музыку.</summary>
    public void StopMusic()
    {
        _musicTarget[_musicActive] = 0f;
        _currentMusic = null;
    }

    private void ApplyMusicVolumes()
    {
        for (int i = 0; i < _musicPlayers.Length; i++)
        {
            // Затухание в линейной амплитуде, громкость в дБ: LinearToDb(0,5) ≈ −6 дБ. Ноль — тишина (−80 дБ).
            float gainDb = _musicGain[i] > 0.0001f ? Mathf.LinearToDb(_musicGain[i]) : -80f;
            _musicPlayers[i].VolumeDb = Mathf.Max(_musicBaseDb[i] + gainDb + _duckDb, -80f);
        }
    }

    // ---------- Кнопки и ползунок ----------

    private void HookTree(Node node)
    {
        OnNodeAdded(node);
        foreach (Node child in node.GetChildren())
            HookTree(child);
    }

    // Вызывается для каждого узла, вошедшего в дерево. Связь — Callable с методом этой автозагрузки: движок рвёт её
    // сам, когда удаляется кнопка (источник) или автозагрузка (получатель), отписываться не нужно.
    private void OnNodeAdded(Node node)
    {
        switch (node)
        {
            case BaseButton button when !button.HasMeta(NoUiSoundMeta):
                var pressed = new Callable(this, MethodName.OnButtonPressed);
                // Кнопку могли вынуть из дерева и вставить обратно: второй раз не подключаем.
                if (button.IsConnected(BaseButton.SignalName.Pressed, pressed))
                    return;
                button.Connect(BaseButton.SignalName.Pressed, pressed);
                // Наведению нужна сама кнопка (выключенная молчит): лямбда с захватом, как [this, button]{…} в C++.
                // Такую связь движок рвёт только вместе с кнопкой, поэтому обработчик проверяет, жива ли автозагрузка.
                button.Connect(Control.SignalName.MouseEntered, Callable.From(() => OnButtonHovered(button)));
                break;

            case Slider slider when slider.HasMeta(PreviewMeta):
                var dragEnded = new Callable(this, MethodName.OnPreviewDragEnded);
                if (!slider.IsConnected(Slider.SignalName.DragEnded, dragEnded))
                    slider.Connect(Slider.SignalName.DragEnded, dragEnded);
                break;
        }
    }

    private void OnButtonPressed() => Play(SoundIds.UiClick);

    // Фокус с клавиатуры не озвучивается: его ставят и сами экраны (GrabFocus при открытии), это был бы лишний звук.
    private void OnButtonHovered(BaseButton button)
    {
        if (IsInstanceValid(this) && IsInstanceValid(button) && !button.Disabled)
            Play(SoundIds.UiHover);
    }

    // Отпустили ползунок «Звуки»: пример на шине Sfx уже с новой громкостью (настройки применяют её по ValueChanged).
    private void OnPreviewDragEnded(bool valueChanged)
    {
        if (valueChanged)
            Play(SoundIds.UiClick);
    }

    // ---------- Сборка ----------

    private void BuildBank()
    {
        if (_bank == null)
        {
            GD.PushError("Sound: не задан набор звуков (_bank в app/sound.tscn), звука не будет.");
            return;
        }

        foreach (SoundDef def in _bank.Sounds)
        {
            if (Validate(def, "звук") && !_sounds.TryAdd(def.Id, new Entry(def)))
                GD.PushError($"Sound: Id {def.Id} в наборе {_bank.Id} повторяется, взят первый.");
        }
        foreach (SoundDef def in _bank.Music)
        {
            if (Validate(def, "музыка") && !_music.TryAdd(def.Id, def))
                GD.PushError($"Sound: Id музыки {def.Id} в наборе {_bank.Id} повторяется, взят первый.");
        }
    }

    private bool Validate(SoundDef? def, string kind)
    {
        if (def == null || def.Id.IsEmpty)
        {
            GD.PushError($"Sound: в наборе {_bank.Id} {kind} без Id, пропущен.");
            return false;
        }
        foreach (AudioStream? stream in def.Streams)
        {
            if (stream == null)
            {
                GD.PushError($"Sound: у {def.Id} в наборе {_bank.Id} пустой файл в Streams, пропущен.");
                return false;
            }
        }
        if (def.Streams.Count == 0)
            GD.PushWarning($"Sound: у {def.Id} в наборе {_bank.Id} нет файлов, звучать не будет.");
        return true;
    }

    private void CreatePlayers()
    {
        _ui = new AudioStreamPlayer[Mathf.Max(_uiVoices, 0)];
        _uiIds = new StringName?[_ui.Length];
        _uiFrames = new ulong[_ui.Length];
        for (int i = 0; i < _ui.Length; i++)
        {
            _ui[i] = new AudioStreamPlayer { Name = $"Ui{i}", Bus = GameSettings.SfxBus, ProcessMode = ProcessModeEnum.Always };
            AddChild(_ui[i]);
        }

        _world = new AudioStreamPlayer3D[Mathf.Max(_worldVoices, 0)];
        _worldIds = new StringName?[_world.Length];
        _worldFrames = new ulong[_world.Length];
        _worldActive = new bool[_world.Length];
        for (int i = 0; i < _world.Length; i++)
        {
            // Без затухания с расстоянием и без приглушения верхов вдали (AttenuationFilterDb = 0): всё на экране
            // звучит ровно. Панорама остаётся. Pausable: на паузе дерева движок сам ставит звук плеера на паузу
            // и после неё продолжает.
            _world[i] = new AudioStreamPlayer3D
            {
                Name = $"World{i}",
                Bus = GameSettings.SfxBus,
                ProcessMode = ProcessModeEnum.Pausable,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled,
                AttenuationFilterDb = 0f,
                MaxDistance = 0f,
                PanningStrength = _panningStrength,
            };
            AddChild(_world[i]);
            // Звук доигран: плеер свободен. Лямбда захватывает копию индекса (как [index] в C++).
            int index = i;
            _world[i].Finished += () => _worldActive[index] = false;
        }

        for (int i = 0; i < _musicPlayers.Length; i++)
        {
            _musicPlayers[i] = new AudioStreamPlayer { Name = $"Music{i}", Bus = GameSettings.MusicBus, ProcessMode = ProcessModeEnum.Always };
            AddChild(_musicPlayers[i]);
        }
        ApplyMusicVolumes();
    }

    private void Warn(StringName id, string message)
    {
        if (_warned.Add(id))
            GD.PushWarning(message);
    }
}
