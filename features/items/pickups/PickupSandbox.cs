using System.Linq;
using Game.Core.Items;
using Game.Core.Stats;
using Game.Player;
using Godot;

namespace Game.Items;

/// <summary>
/// Тестовая сцена добычи: арена, герой, камера и <see cref="LootController"/> без захода и без HUD (HUD правее
/// предметов в порядке фич, CLAUDE.md, правило 3 зависимостей). Смерти врагов изображают клавиши, состояние добычи
/// и героя пишется в надпись на экране. В игру не входит.
/// <list type="bullet">
/// <item>E — «убит» усиленный воин в трёх метрах перед героем (<c>DropFor("elite_warrior", …)</c>): предмет всегда.</item>
/// <item>N — «убит» мелкий скелет там же: в основном одно золото.</item>
/// <item>H — герою урон <c>_hurtAmount</c>: проверить зелье здоровья.</item>
/// <item>R — новый заход добычи: здоровье полное, арена чистая, усиления сняты, добыча захода пуста.</item>
/// </list>
/// </summary>
public partial class PickupSandbox : Node3D
{
    [Export] private Hero _hero = null!;
    [Export] private LootController _loot = null!;
    [Export] private Node3D _pickupsRoot = null!;
    [Export] private Node3D _heroStart = null!;
    [Export] private Label _info = null!;
    [Export] private ItemDatabaseDef _itemDatabase = null!;
    [Export] private LootTableMapDef _lootMap = null!;

    /// <summary>Зерно добычи: одинаковое зерно и одинаковые нажатия дают одинаковую добычу.</summary>
    [Export] private ulong _seed = 12345;

    /// <summary>Ступень сложности: уровень выпадающих предметов.</summary>
    [Export] private int _tier = 1;

    /// <summary>Сколько предметов поместится в рюкзак захода. 0 — проверить «Рюкзак полон».</summary>
    [Export] private int _freeBackpackSlots = 20;

    /// <summary>Урон герою по клавише H.</summary>
    [Export] private float _hurtAmount = 40f;

    /// <summary>На каком расстоянии перед героем «умирает» враг.</summary>
    [Export] private float _dropDistance = 3f;

    private string _lastEvent = "";

    public override void _Ready()
    {
        // Дети уже прошли _Ready: арена, герой и контроллер добычи готовы.
        _hero.GlobalPosition = _heroStart.GlobalPosition;

        // Контроллер — дочерний узел песочницы и живёт столько же: отписка не нужна.
        _loot.GoldChanged += total => _lastEvent = $"золото захода: {total}";
        _loot.ItemPicked += (name, rarity, named, _) =>
            _lastEvent = $"подобран предмет {name} ({(named ? "именной, " : "")}{(Rarity)rarity})";
        _loot.BackpackFull += () => _lastEvent = "рюкзак полон";
        _loot.BuffStarted += (kind, duration) => _lastEvent = $"усиление {(BuffKind)kind} на {duration:0.#} с";
        _loot.BuffEnded += kind => _lastEvent = $"усиление {(BuffKind)kind} кончилось";
        _loot.ManaPotionPicked += fraction => _lastEvent = $"зелье маны: {fraction:P0} (в песочнице к мане не подключено)";

        StartLoot();
    }

    public override void _Process(double delta)
    {
        StatBlock stats = _hero.Stats.Block;
        string buffs = string.Join(", ", System.Enum.GetValues<BuffKind>()
            .Where(k => _loot.BuffTimeLeft((int)k) > 0f)
            .Select(k => $"{k} {_loot.BuffTimeLeft((int)k):0.0} с"));
        _info.Text =
            "E — убит усиленный воин, N — убит мелкий скелет, H — урон герою, R — заново\n" +
            $"HP {_hero.Health.Current:0}/{_hero.Health.MaxHealth:0}   " +
            $"MoveSpeed {stats.Get(StatId.MoveSpeed):0.##}   MeleePower {stats.Get(StatId.MeleePower):0.##}   " +
            $"RangedPower {stats.Get(StatId.RangedPower):0.##}\n" +
            $"Золото захода {_loot.GoldCollected} (не забрано {_loot.RunGold}), предметов {_loot.RunItems.Count}, " +
            $"свободно {_loot.FreeItemSlots}, лежит {_loot.Pickups.Count}\n" +
            $"Усиления: {(buffs.Length == 0 ? "нет" : buffs)}\n" +
            _lastEvent;
    }

    // Отладочная сцена: клавиши проверяются напрямую, без действий ввода из project.godot.
    // E, N, H, R не заняты ни одним действием.
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.Keycode)
        {
            case Key.E:
                DropInFront("elite_warrior");
                break;
            case Key.N:
                DropInFront("skeleton_minion");
                break;
            case Key.H:
                _hero.Health.TakeDamage(_hurtAmount);
                break;
            case Key.R:
                _hero.Health.Restore();
                StartLoot();
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>«Убивает» врага <paramref name="enemyId"/> в <c>_dropDistance</c> метрах перед героем. Для проверок скриптом.</summary>
    public void DropInFront(string enemyId)
    {
        // Перед героя — −Z его корня (CLAUDE.md, «Проверено на шаге 1»). Высота — пол.
        Vector3 forward = -_hero.GlobalBasis.Z;
        forward.Y = 0f;
        Vector3 position = _hero.GlobalPosition + forward.Normalized() * _dropDistance;
        position.Y = 0f;
        _loot.DropFor(enemyId, position);
    }

    private void StartLoot()
    {
        _loot.Setup(_hero, _hero.Health, _hero.Stats, _pickupsRoot, _itemDatabase, _lootMap, _tier, _seed, _freeBackpackSlots);
        _lastEvent = $"новый заход: зерно {_seed}, ступень {_tier}, мест в рюкзаке {_freeBackpackSlots}";
    }
}
