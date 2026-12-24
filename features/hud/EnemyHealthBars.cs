using System.Collections.Generic;
using Game.Enemies;
using Game.Shared;
using Godot;

namespace Game.Hud;

/// <summary>
/// Полоски здоровья над ранеными врагами. Один узел во весь экран рисует все полоски сам (<see cref="_Draw"/>):
/// точка над головой врага проецируется камерой окна в координаты холста, как у стрелок за кадром.
/// Врагов ему передаёт HudRoot (<see cref="TrackEnemy"/> по RunController.EnemySpawned); модель — их HealthComponent,
/// виджет её только читает и подписок не держит: здоровье опрашивается каждый кадр.
/// Полоска появляется с первым уроном (здоровье ниже максимума) и остаётся, даже если врага вылечили до полного;
/// показывает долю текущего здоровья от текущего максимума (с множителем ступени и модификаторами).
/// Убирается со смертью врага; удалённый враг уходит из списка в ближайшем кадре. Босс полоски над головой не получает:
/// у него большая полоска сверху экрана (BossHealthBar). Элита (EnemyDef.IsElite) — крупнее и в своей рамке.
/// Враги позади камеры и за краем экрана не рисуются. Узел щелчков не ловит (mouse_filter = Ignore).
/// </summary>
public partial class EnemyHealthBars : Control
{
    /// <summary>На сколько выше верха тела врага (Enemy.BodyTopHeight) стоит нижний край полоски, м.</summary>
    [Export] private float _headOffset = 0.08f;

    /// <summary>Размер полоски обычного врага в координатах холста (база 1152 × 648), px: ширина и высота заполнения.</summary>
    [Export] private Vector2 _size = new(38f, 5f);

    /// <summary>Толщина рамки обычного врага, px.</summary>
    [Export] private float _border = 1f;

    /// <summary>Размер полоски элиты, px.</summary>
    [Export] private Vector2 _eliteSize = new(56f, 7f);

    /// <summary>Толщина рамки элиты, px.</summary>
    [Export] private float _eliteBorder = 2f;

    [Export] private Color _fillColor = new(0.86f, 0.17f, 0.13f);
    [Export] private Color _backgroundColor = new(0.08f, 0.06f, 0.06f, 0.75f);
    [Export] private Color _borderColor = new(0f, 0f, 0f, 0.85f);
    [Export] private Color _eliteBorderColor = new(1f, 0.78f, 0.25f);

    /// <summary>Общая непрозрачность полосок (0–1): толпа не закрывает арену сплошной красной кашей.</summary>
    [Export] private float _opacity = 0.9f;

    // Враг, за которым виджет следит. class, а не struct: флаг «был ранен» меняется на месте.
    private sealed class Entry
    {
        public Entry(Enemy enemy, HealthComponent health, float barHeight, bool isElite)
        {
            Enemy = enemy;
            Health = health;
            BarHeight = barHeight;
            IsElite = isElite;
        }

        public Enemy Enemy { get; }
        public HealthComponent Health { get; }
        public float BarHeight { get; }
        public bool IsElite { get; }
        public bool Wounded;
        // Что нарисовано в этом кадре: видна ли полоска, доля и прямоугольник рамки в координатах холста.
        public bool Shown;
        public float Fraction;
        public Rect2 Rect;
    }

    // Полоска к отрисовке: только числа, без ссылок на врагов. _Draw идёт позже _Process того же кадра, а враг мог
    // за это время уйти из дерева: рисовальщик узлов врагов не трогает.
    private readonly record struct Bar(Rect2 Rect, float Fraction, bool IsElite);

    // Сравнение для сортировки: полоски выше на экране (дальше от камеры) рисуются раньше, ближние — поверх.
    // Один объект на всё время: сортировка в кадре ничего не создаёт (как статический функтор в C++).
    private sealed class ByScreenY : IComparer<Bar>
    {
        public static readonly ByScreenY Instance = new();
        public int Compare(Bar a, Bar b) => a.Rect.Position.Y.CompareTo(b.Rect.Position.Y);
    }

    private readonly List<Entry> _entries = new();
    private readonly List<Bar> _bars = new();
    private bool _enabled = true;
    private bool _drawnAny;

    /// <summary>Показывать полоски. Выключение сразу убирает видимые; раненых виджет помнит и дальше. Галочка настроек.</summary>
    [Export]
    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            Visible = value;
            if (!value)
            {
                _bars.Clear();
                foreach (Entry entry in _entries)
                    entry.Shown = false;
                QueueRedraw();
            }
        }
    }

    /// <summary>За сколькими врагами виджет следит сейчас (живые, не боссы). Для проверок.</summary>
    public int TrackedCount => _entries.Count;

    /// <summary>Сколько из них ранено. Для проверок.</summary>
    public int WoundedCount
    {
        get
        {
            int count = 0;
            foreach (Entry entry in _entries)
            {
                if (entry.Wounded)
                    count++;
            }
            return count;
        }
    }

    /// <summary>Сколько полосок нарисовано в последнем кадре. Для проверок.</summary>
    public int VisibleBarCount => _bars.Count;

    /// <summary>Следит ли виджет за врагом. Для проверок.</summary>
    public bool IsTracked(Node3D enemy) => Find(enemy) != null;

    /// <summary>Нарисована ли полоска врага в последнем кадре. Для проверок.</summary>
    public bool IsBarVisible(Node3D enemy) => Find(enemy) is { Shown: true };

    /// <summary>Доля здоровья на полоске врага (0–1) в последнем кадре; −1, если полоски нет. Для проверок.</summary>
    public float FractionOf(Node3D enemy) => Find(enemy) is { Shown: true } entry ? entry.Fraction : -1f;

    /// <summary>Полоска врага в виде элиты. Для проверок.</summary>
    public bool IsEliteBar(Node3D enemy) => Find(enemy) is { IsElite: true };

    /// <summary>Прямоугольник полоски с рамкой в координатах холста в последнем кадре; пустой, если её нет. Для проверок.</summary>
    public Rect2 BarRectOf(Node3D enemy) => Find(enemy) is { Shown: true } entry ? entry.Rect : new Rect2();

    /// <summary>
    /// Начинает следить за врагом. Повторный вызов с тем же врагом, мёртвый враг и босс (EnemyDef.IsBoss) — ничего
    /// не делают. Полоска появится, когда здоровье врага упадёт ниже максимума.
    /// </summary>
    public void TrackEnemy(Enemy enemy)
    {
        if (!IsInstanceValid(enemy) || enemy.IsDead || enemy.Def is { IsBoss: true } || Find(enemy) != null)
            return;

        bool isElite = enemy.Def is { IsElite: true };
        // Высота формы тела за жизнь врага не меняется: считаем один раз.
        _entries.Add(new Entry(enemy, enemy.Health, enemy.BodyTopHeight + _headOffset, isElite));
    }

    /// <summary>Перестаёт следить за всеми врагами и убирает полоски.</summary>
    public void Clear()
    {
        _entries.Clear();
        _bars.Clear();
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        Camera3D? camera = _enabled ? GetViewport().GetCamera3D() : null;
        Vector2 size = Size;
        var screen = new Rect2(Vector2.Zero, size);
        _bars.Clear();

        // Обход с конца: удаление по индексу не сдвигает ещё не пройденные элементы (как erase в цикле от end() в C++).
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry entry = _entries[i];
            entry.Shown = false;

            // Удалён или ушёл из дерева, умер — ссылок не держим: полоска над трупом не висит.
            if (!IsInstanceValid(entry.Enemy) || !IsInstanceValid(entry.Health) || entry.Enemy.IsDead
                || entry.Health.IsDead || !entry.Enemy.IsInsideTree())
            {
                _entries.RemoveAt(i);
                continue;
            }

            float max = entry.Health.MaxHealth;
            float current = entry.Health.Current;
            if (current < max)
                entry.Wounded = true;
            if (!entry.Wounded || camera == null || max <= 0f)
                continue;

            Vector3 world = entry.Enemy.GlobalPosition + Vector3.Up * entry.BarHeight;
            // Точка позади камеры проецируется зеркально через центр экрана (CLAUDE.md, шаг 3): такие не рисуем.
            if (camera.IsPositionBehind(world))
                continue;
            Vector2 anchor = camera.UnprojectPosition(world);
            if (!screen.HasPoint(anchor))
                continue;

            Vector2 barSize = entry.IsElite ? _eliteSize : _size;
            float border = entry.IsElite ? _eliteBorder : _border;
            // Нижний край полоски — на точке над головой, полоска растёт вверх и стоит по центру.
            var rect = new Rect2(
                anchor.X - barSize.X / 2f - border,
                anchor.Y - barSize.Y - border * 2f,
                barSize.X + border * 2f,
                barSize.Y + border * 2f);

            entry.Shown = true;
            entry.Fraction = Mathf.Clamp(current / max, 0f, 1f);
            entry.Rect = rect;
            _bars.Add(new Bar(rect, entry.Fraction, entry.IsElite));
        }

        _bars.Sort(ByScreenY.Instance);

        // _Draw вызывается только по запросу. Просим каждый кадр, пока есть что рисовать, и ещё раз, чтобы стереть.
        if (_bars.Count > 0 || _drawnAny)
            QueueRedraw();
        _drawnAny = _bars.Count > 0;
    }

    public override void _Draw()
    {
        foreach (Bar bar in _bars)
        {
            float border = bar.IsElite ? _eliteBorder : _border;
            Color borderColor = bar.IsElite ? _eliteBorderColor : _borderColor;
            Rect2 inner = bar.Rect.Grow(-border);

            DrawRect(bar.Rect, Faded(borderColor));
            DrawRect(inner, Faded(_backgroundColor));
            if (bar.Fraction > 0f)
                DrawRect(new Rect2(inner.Position, inner.Size.X * bar.Fraction, inner.Size.Y), Faded(_fillColor));
        }
    }

    private Color Faded(Color color) => color with { A = color.A * _opacity };

    // Линейный поиск: врагов на волну десятки, а вызывают его появление врага и проверки, не каждый кадр.
    private Entry? Find(Node3D enemy)
    {
        foreach (Entry entry in _entries)
        {
            if (entry.Enemy == enemy)
                return entry;
        }
        return null;
    }
}
