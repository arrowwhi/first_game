using System.Text;
using Game.Core.Stats;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Тестовая сцена магического оружия: герой с посохом, мишени кучкой (для удара по площади), движущаяся мишень
/// (для наведения), мишень за стеной и мелкие скелеты. Клавиши: Tab — сменить посох (форму), 1 и 2 — выбрать посох,
/// R — восстановить мишени, M — остановить или пустить движущуюся мишень.
/// Посох — дочерний узел героя, сюда он приходит через [Export]; класс героя скрипту не нужен.
/// Открытые методы — для проверки без окна. В игру не входит.
/// </summary>
public partial class MagicWeaponTest : Node3D
{
    /// <summary>Посох героя: его Setup зовётся с другим описанием при смене формы.</summary>
    [Export] private MagicWeapon _weapon = null!;

    /// <summary>Посохи, между которыми переключает Tab, по порядку клавиш 1, 2.</summary>
    [Export] private Godot.Collections.Array<MagicWeaponDef> _staffs = new();

    /// <summary>Характеристики героя: тестовой сцене нужен Интеллект, чтобы было видно усиление магии.</summary>
    [Export] private StatsComponent _heroStats = null!;

    /// <summary>Интеллект героя в этой сцене (у героя по умолчанию 0).</summary>
    [Export] private float _heroIntelligence = 10f;

    [Export] private StatRulesDef _targetRules = null!;

    /// <summary>Здоровье и характеристики мишеней в одном порядке; буквы подписаны над мишенями.</summary>
    [Export] private Godot.Collections.Array<HealthComponent> _targetHealth = new();
    [Export] private Godot.Collections.Array<StatsComponent> _targetStats = new();

    /// <summary>Буквы мишеней для подсказки, по одной на мишень, в том же порядке.</summary>
    [Export] private string _targetLetters = "";

    /// <summary>Мишень, которая ходит из стороны в сторону по X.</summary>
    [Export] private Node3D _mover = null!;

    /// <summary>Размах движения мишени, м, и угловая частота, рад/с.</summary>
    [Export] private float _moveAmplitude = 4f;
    [Export] private float _moveFrequency = 1.2f;

    [Export] private Label _info = null!;

    private int _staffIndex;
    private Vector3 _moverOrigin;
    private float _moveTime;

    /// <summary>Двигается ли мишень сама. Проверки выключают и двигают её вручную.</summary>
    public bool MoverEnabled { get; set; } = true;

    /// <summary>Номер текущего посоха в _staffs.</summary>
    public int StaffIndex => _staffIndex;

    public override void _Ready()
    {
        // Дети готовы раньше родителя: герой уже настроил свои характеристики, здесь только меняем Интеллект.
        _heroStats.Block.SetBase(StatId.Intelligence, _heroIntelligence);

        foreach (StatsComponent stats in _targetStats)
            stats.Setup(_targetRules.ToSpec(), 0f, 0f, 0f, 0f);

        _weapon.ProjectileParent = this;
        _moverOrigin = _mover.Position;
        if (_staffs.Count > 0)
            SelectStaff(0);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Отладочные клавиши тестовой сцены, не действия ввода игры.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.Tab: SelectStaff((_staffIndex + 1) % Mathf.Max(_staffs.Count, 1)); break;
            case Key.Key1: SelectStaff(0); break;
            case Key.Key2: SelectStaff(1); break;
            case Key.R: RestoreTargets(); break;
            case Key.M: MoverEnabled = !MoverEnabled; break;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!MoverEnabled)
            return;

        _moveTime += (float)delta;
        _mover.Position = _moverOrigin + Vector3.Right * (_moveAmplitude * Mathf.Sin(_moveFrequency * _moveTime));
    }

    public override void _Process(double delta)
    {
        MagicWeaponDef? staff = _staffs.Count > 0 ? _staffs[_staffIndex] : null;
        string form = staff?.Form == MagicForm.Area ? "удар по площади" : "наводящийся снаряд";
        var text = new StringBuilder();
        text.Append("ЛКМ — атака, WASD — бег, Tab (1, 2) — сменить посох, R — восстановить мишени, M — движение мишени\n");
        text.Append($"Посох: {staff?.Id ?? "нет"} ({form}), урон {_weapon.Damage:0.#}, Интеллект {_heroIntelligence:0}\n");
        for (int i = 0; i < _targetHealth.Count; i++)
        {
            HealthComponent health = _targetHealth[i];
            // Мишень могли удалить (проверка без окна): IsInstanceValid — узел ещё жив в движке.
            if (!IsInstanceValid(health))
                continue;
            char letter = i < _targetLetters.Length ? _targetLetters[i] : '?';
            text.Append($"{letter}: {health.Current:0.##}/{health.MaxHealth:0}   ");
        }
        _info.Text = text.ToString();
    }

    /// <summary>Делает текущим посох с этим номером: зовёт Setup оружия с его описанием.</summary>
    public void SelectStaff(int index)
    {
        if (index < 0 || index >= _staffs.Count)
            return;

        _staffIndex = index;
        _weapon.Setup(_staffs[index]);
    }

    /// <summary>Возвращает мишеням полное здоровье.</summary>
    public void RestoreTargets()
    {
        foreach (HealthComponent health in _targetHealth)
        {
            if (IsInstanceValid(health))
                health.Restore();
        }
    }
}
