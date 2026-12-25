using System;
using System.Collections.Generic;
using System.Linq;
using Game.Enemies;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Hud;

/// <summary>
/// Презентер отклика на попадание (шаг 12): цифры урона и лечения над целью, вспышка частиц в точке удара и тряска камеры.
/// Модели — компоненты целей: HurtboxComponent.HitResolved (урон, поглощённое щитом, крит) и HealthComponent.Healed.
/// Цели ему передаёт HudRoot: героя (SetupHero) и каждого врага волны (TrackEnemy). Сами цели, оружие и камера
/// об отклике не знают. Камеру трясёт через FollowCamera.AddShake текущей камеры окна.
/// Узлы надписей и частиц лежат внутри этого узла; их число ограничено (_maxNumbers, _maxEffects): сверх предела
/// самая старая надпись переиспользуется, а новая вспышка пропускается. Надписи и вспышки удаляются сами.
/// Шаг 14: при смене комнаты HudRoot убирает их все сразу (<see cref="ClearAll"/>): комнаты стоят в одном начале
/// координат, и цифры прошлой комнаты висели бы в мире новой.
/// </summary>
public partial class HitFeedback : Node3D
{
    /// <summary>Сцена надписи (DamageNumber).</summary>
    [Export] private PackedScene _numberScene = null!;

    /// <summary>Вспышка обычного попадания. Сцены вспышек — в assets/own/vfx/, без кода.</summary>
    [Export] private PackedScene? _hitEffect;

    /// <summary>Вспышка критического попадания: крупнее и ярче.</summary>
    [Export] private PackedScene? _critEffect;

    /// <summary>Вспышка удара, принятого щитом.</summary>
    [Export] private PackedScene? _blockEffect;

    /// <summary>Сколько надписей живёт одновременно. Сверх предела переиспользуется самая старая.</summary>
    [Export] private int _maxNumbers = 40;

    /// <summary>Сколько вспышек живёт одновременно. Сверх предела самая старая удаляется.</summary>
    [Export] private int _maxEffects = 24;

    // ---------- Вид надписей ----------

    [Export] private Color _enemyHitColor = new(1f, 0.95f, 0.85f);
    [Export] private Color _critColor = new(1f, 0.72f, 0.1f);
    [Export] private Color _heroHitColor = new(1f, 0.3f, 0.25f);
    [Export] private Color _healColor = new(0.35f, 1f, 0.4f);
    [Export] private Color _blockColor = new(0.55f, 0.8f, 1f);

    /// <summary>Размер шрифта обычной надписи, px шрифта (с pixel_size надписи 0,01 м это 0,4 м).</summary>
    [Export] private int _fontSize = 40;

    /// <summary>Размер шрифта критического удара.</summary>
    [Export] private int _critFontSize = 64;

    /// <summary>Надпись удара, целиком или частично принятого щитом.</summary>
    [Export] private string _blockText = "Блок";

    /// <summary>Надпись удара, целиком или частично поглощённого барьером мага (шаг 13).</summary>
    [Export] private string _barrierText = "Барьер";

    /// <summary>Хвост критической надписи: «25!».</summary>
    [Export] private string _critSuffix = "!";

    /// <summary>Высота появления надписи над ногами цели, м. У врага — не ниже, чем <see cref="_numberAboveEnemyTop"/> над его телом.</summary>
    [Export] private float _numberHeight = 2.5f;

    /// <summary>
    /// На сколько выше верха тела врага (Enemy.BodyTopHeight) появляется надпись над ним, м: над полоской здоровья
    /// (EnemyHealthBars), а не на ней. У высоких врагов (элита, босс) надпись поэтому выше <see cref="_numberHeight"/>.
    /// </summary>
    [Export] private float _numberAboveEnemyTop = 0.9f;

    /// <summary>Разброс точки появления по горизонтали, м: надписи от частых ударов не ложатся друг на друга.</summary>
    [Export] private float _numberSpread = 0.35f;

    /// <summary>Высота вспышки над ногами цели, м (примерно грудь).</summary>
    [Export] private float _effectHeight = 1.2f;

    /// <summary>На сколько вспышка смещена от центра цели к источнику удара, м: на поверхность тела.</summary>
    [Export] private float _effectTowardSource = 0.4f;

    // ---------- Тряска ----------

    /// <summary>Сила тряски при уроне по герою.</summary>
    [Export] private float _shakeHeroHit = 0.3f;

    /// <summary>Сила тряски при пробитии щита.</summary>
    [Export] private float _shakeShieldBreak = 0.5f;

    /// <summary>Сила тряски при срабатывании круга босса (удар по площади), где бы он ни был.</summary>
    [Export] private float _shakeBossArea = 0.45f;

    /// <summary>Сила тряски при смерти босса.</summary>
    [Export] private float _shakeBossDeath = 0.8f;

    // Цель, на чьи сигналы подписан отклик. Делегаты хранятся, чтобы потом отписаться именно ими
    // (лямбда при каждом создании — новый объект, как новая std::function в C++).
    private sealed class Target
    {
        public Target(Node3D owner, bool isHero)
        {
            Owner = owner;
            IsHero = isHero;
        }

        public Node3D Owner { get; }
        public bool IsHero { get; }
        // Высота надписи над ногами цели, м: у врага — над его головой и полоской здоровья.
        public float NumberHeight;
        // Разброс надписи по глубине только от камеры (−Z: камера смотрит вдоль −Z и не поворачивается): ближе к камере
        // надпись сползала бы на экране вниз, на полоску здоровья врага.
        public bool SpreadAwayOnly;
        public HurtboxComponent? Hurtbox;
        public HealthComponent? Health;
        public HurtboxComponent.HitResolvedEventHandler? OnHit;
        public HealthComponent.HealedEventHandler? OnHealed;
        public Action? OnExiting;

        // Только у босса: его смерть и круги удара по площади.
        public Enemy? Boss;
        public Enemy.DiedEventHandler? OnBossDied;
        public AreaAttackState? AreaAttack;
        public AreaStrike? SeenStrike;
    }

    // Dictionary — хеш-таблица, как std::unordered_map в C++; ключ — узел цели, сравнивается по ссылке.
    private readonly Dictionary<Node3D, Target> _targets = new();
    private readonly List<Target> _bosses = new();

    // Живые надписи и вспышки, от старых к новым. Удалённые сами собой выбрасываются при следующем показе.
    private readonly List<DamageNumber> _numbers = new();
    private readonly List<Node3D> _effects = new();

    private Hero? _hero;
    private Shield? _boundShield;
    private bool _numbersEnabled = true;
    private bool _effectsEnabled = true;
    private readonly Random _rng = new();

    /// <summary>Показывать цифры урона и лечения. Выключение сразу убирает видимые. Переключатель для настроек.</summary>
    [Export]
    public bool DamageNumbersEnabled
    {
        get => _numbersEnabled;
        set
        {
            _numbersEnabled = value;
            if (!value)
                ClearNumbers();
        }
    }

    /// <summary>Показывать вспышки частиц в точке удара. Выключение сразу убирает видимые. Переключатель для настроек.</summary>
    [Export]
    public bool HitEffectsEnabled
    {
        get => _effectsEnabled;
        set
        {
            _effectsEnabled = value;
            if (!value)
                ClearEffects();
        }
    }

    /// <summary>Сколько надписей сейчас живо. Для проверок.</summary>
    public int LiveNumberCount
    {
        get
        {
            PruneDead();
            return _numbers.Count;
        }
    }

    /// <summary>Сколько вспышек сейчас живо. Для проверок.</summary>
    public int LiveEffectCount
    {
        get
        {
            PruneDead();
            return _effects.Count(e => !e.IsQueuedForDeletion());
        }
    }

    /// <summary>На сколько целей отклик подписан сейчас. Для проверок.</summary>
    public int TrackedCount => _targets.Count;

    /// <summary>
    /// Убирает все надписи и вспышки сразу: узлы вынимаются из дерева в этом же вызове и удаляются в конце кадра.
    /// Подписки на цели и переключатели не меняются, следующий удар снова показывает цифру и вспышку. Пределы после
    /// очистки считаются с нуля: вынутые узлы уже не в дереве, поэтому в этом же кадре вместе с новыми их не больше
    /// <c>_maxNumbers</c> и <c>_maxEffects</c>. Зовёт HudRoot при смене комнаты бесконечного режима.
    /// </summary>
    public void ClearAll()
    {
        ClearNumbers();
        ClearEffects();
    }

    /// <summary>
    /// Подключает героя: красные цифры урона по нему, «Блок» щита и «Барьер» барьера, зелёные цифры лечения, тряска при уроне
    /// и при пробитии щита. Повторный вызов с другим героем отключает прежнего.
    /// </summary>
    public void SetupHero(Hero hero)
    {
        if (_hero != null && _hero != hero && IsInstanceValid(_hero))
            Untrack(_hero);
        _hero = hero;
        if (!IsInsideTree())
            return;

        Track(hero, hero.Health, isHero: true);
        BindShield(hero.Shield);
    }

    /// <summary>
    /// Подключает врага: цифры урона по нему и вспышки. У босса (EnemyDef.IsBoss) ещё тряска при его смерти
    /// и при каждом срабатывании его круга удара по площади. Повторный вызов с тем же врагом ничего не делает.
    /// Отписка — сама, когда враг выходит из дерева.
    /// </summary>
    public void TrackEnemy(Enemy enemy)
    {
        Target? target = Track(enemy, enemy.Health, isHero: false);
        if (target == null)
            return;
        target.NumberHeight = Mathf.Max(_numberHeight, enemy.BodyTopHeight + _numberAboveEnemyTop);
        target.SpreadAwayOnly = true;
        if (enemy.Def is not { IsBoss: true })
            return;

        target.Boss = enemy;
        target.OnBossDied = () => Shake(_shakeBossDeath);
        enemy.Died += target.OnBossDied;
        target.AreaAttack = FirstChildOfType<AreaAttackState>(enemy.StateMachine);
        target.SeenStrike = target.AreaAttack?.LastStrike;
        _bosses.Add(target);
    }

    /// <summary>
    /// Подключает любую цель с дочерними HurtboxComponent и HealthComponent (мишень тестовой сцены): цифры урона
    /// и лечения цветами врага, вспышки. Компоненты ищутся среди прямых детей по типу.
    /// </summary>
    public void TrackTarget(Node3D owner)
    {
        Track(owner, FirstChildOfType<HealthComponent>(owner), isHero: false);
    }

    public override void _EnterTree()
    {
        // Повторный вход в дерево: подписки сняты в _ExitTree, героя возвращаем. Врагов вернёт HudRoot
        // (при повторной привязке захода он заново передаёт живых врагов).
        if (_hero != null && IsInstanceValid(_hero))
            SetupHero(_hero);
    }

    public override void _ExitTree()
    {
        // Копия ключей: Untrack меняет словарь, а менять коллекцию во время обхода нельзя (как инвалидация итераторов в C++).
        foreach (Node3D owner in new List<Node3D>(_targets.Keys))
            Untrack(owner);
        UnbindShield();
    }

    public override void _Process(double delta)
    {
        // Круги босса: состояние удара по площади отдаёт последний поставленный круг. Новый — подписываемся на его
        // срабатывание. Через Connect с методом этого узла: круг живёт в мире и может пережить отклик, а такую связь
        // движок рвёт сам, когда подписчик удалён.
        foreach (Target boss in _bosses)
        {
            AreaStrike? strike = boss.AreaAttack?.LastStrike;
            if (strike == null || strike == boss.SeenStrike)
                continue;
            boss.SeenStrike = strike;
            strike.Connect(AreaStrike.SignalName.Struck, Callable.From(OnBossStrikeStruck));
        }
    }

    // ---------- Подписки ----------

    private Target? Track(Node3D owner, HealthComponent? health, bool isHero)
    {
        if (!IsInstanceValid(owner) || _targets.ContainsKey(owner))
            return null;

        var target = new Target(owner, isHero)
        {
            Hurtbox = FirstChildOfType<HurtboxComponent>(owner),
            Health = health,
            NumberHeight = _numberHeight,
        };

        // Лямбды захватывают target: обработчик знает, чья это цель (в C++ — лямбда с захватом по значению).
        if (target.Hurtbox != null)
        {
            target.OnHit = (dealt, absorbed, isCritical, source) => OnHitResolved(target, dealt, absorbed, isCritical, source);
            target.Hurtbox.HitResolved += target.OnHit;
        }
        if (target.Health != null)
        {
            target.OnHealed = amount => OnHealed(target, amount);
            target.Health.Healed += target.OnHealed;
        }
        target.OnExiting = () => Untrack(owner);
        owner.TreeExiting += target.OnExiting;

        _targets[owner] = target;
        return target;
    }

    private void Untrack(Node3D owner)
    {
        // TryGetValue — поиск с выдачей значения, как find() у std::unordered_map с проверкой на end().
        if (!_targets.TryGetValue(owner, out Target? target))
            return;
        _targets.Remove(owner);
        _bosses.Remove(target);

        // Компоненты цели могли быть удалены раньше (IsInstanceValid — проверка висячего указателя, которой в C++ нет).
        if (target.Hurtbox != null && target.OnHit != null && IsInstanceValid(target.Hurtbox))
            target.Hurtbox.HitResolved -= target.OnHit;
        if (target.Health != null && target.OnHealed != null && IsInstanceValid(target.Health))
            target.Health.Healed -= target.OnHealed;
        if (target.Boss != null && target.OnBossDied != null && IsInstanceValid(target.Boss))
            target.Boss.Died -= target.OnBossDied;
        if (target.OnExiting != null && IsInstanceValid(owner))
            owner.TreeExiting -= target.OnExiting;

        if (target.IsHero)
            UnbindShield();
    }

    private void BindShield(Shield shield)
    {
        UnbindShield();
        _boundShield = shield;
        _boundShield.BrokenChanged += OnShieldBrokenChanged;
    }

    private void UnbindShield()
    {
        if (_boundShield != null && IsInstanceValid(_boundShield))
            _boundShield.BrokenChanged -= OnShieldBrokenChanged;
        _boundShield = null;
    }

    // Первый прямой ребёнок нужного типа: компоненты цели лежат прямо под ней (так же враг ищет здоровье цели).
    private static T? FirstChildOfType<T>(Node? parent) where T : class
    {
        if (parent == null)
            return null;
        foreach (Node child in parent.GetChildren())
        {
            if (child is T found)
                return found;
        }
        return null;
    }

    // ---------- Отклик ----------

    private void OnHitResolved(Target target, float dealt, float absorbed, bool isCritical, Vector3 source)
    {
        if (!IsInstanceValid(target.Owner))
            return;

        Vector3 feet = target.Owner.GlobalPosition;
        if (absorbed > 0f)
        {
            // Блок чуть выше цифры урона: при частичном блоке обе надписи видны. Кто принял удар, говорит перехватчик
            // зоны цели: барьер мага или щит (у героя он один, его ставит приём класса — Hero.SetupMove).
            string absorbedText = target.Hurtbox?.Guard is Barrier ? _barrierText : _blockText;
            ShowNumber(absorbedText, _blockColor, _fontSize, feet + Vector3.Up * 0.35f, target);
            SpawnEffect(_blockEffect, EffectPoint(feet, source));
        }

        if (dealt <= 0f)
            return;

        string text = FormatAmount(dealt);
        if (target.IsHero)
            text = "-" + text;
        if (isCritical)
            text += _critSuffix;
        Color color = target.IsHero ? _heroHitColor : isCritical ? _critColor : _enemyHitColor;
        ShowNumber(text, color, isCritical ? _critFontSize : _fontSize, feet, target);
        SpawnEffect(isCritical ? _critEffect : _hitEffect, EffectPoint(feet, source));

        if (target.IsHero)
            Shake(_shakeHeroHit);
    }

    private void OnHealed(Target target, float amount)
    {
        // Лечение меньше половины единицы (вампиризм с удара по толпе) не показывается: иначе «+1» на каждую цель.
        if (amount >= 0.5f && IsInstanceValid(target.Owner))
            ShowNumber("+" + FormatAmount(amount), _healColor, _fontSize, target.Owner.GlobalPosition, target);
    }

    private void OnShieldBrokenChanged(bool broken)
    {
        if (broken)
            Shake(_shakeShieldBreak);
    }

    private void OnBossStrikeStruck()
    {
        Shake(_shakeBossArea);
    }

    private void Shake(float strength)
    {
        // Камера — текущая камера окна, как у стрелок за кадром: другой камеры, кроме следящей, в игре нет.
        if (GetViewport()?.GetCamera3D() is FollowCamera camera)
            camera.AddShake(strength);
    }

    // Целое число, у положительного не меньше 1: 0,4 урона не показывается нулём.
    private static string FormatAmount(float amount)
    {
        int shown = Mathf.RoundToInt(amount);
        if (amount > 0f && shown < 1)
            shown = 1;
        return shown.ToString();
    }

    private Vector3 EffectPoint(Vector3 feet, Vector3 source)
    {
        Vector3 toSource = source - feet;
        toSource.Y = 0f;
        Vector3 shift = toSource.LengthSquared() > 1e-6f ? toSource.Normalized() * _effectTowardSource : Vector3.Zero;
        return feet + Vector3.Up * _effectHeight + shift;
    }

    // ---------- Надписи и вспышки ----------

    private void ShowNumber(string text, Color color, int fontSize, Vector3 feet, Target target)
    {
        if (!_numbersEnabled || _maxNumbers <= 0)
            return;

        PruneDead();
        DamageNumber number;
        if (_numbers.Count >= _maxNumbers)
        {
            // Предел: самая старая надпись показывает новое число, новых узлов не появляется.
            number = _numbers[0];
            _numbers.RemoveAt(0);
        }
        else
        {
            number = _numberScene.Instantiate<DamageNumber>();
            AddChild(number);
        }

        float dx = ((float)_rng.NextDouble() * 2f - 1f) * _numberSpread;
        float dz = ((float)_rng.NextDouble() * 2f - 1f) * _numberSpread;
        if (target.SpreadAwayOnly)
            dz = -Mathf.Abs(dz);
        number.Play(text, color, fontSize, feet + new Vector3(dx, target.NumberHeight, dz));
        _numbers.Add(number);
    }

    private void SpawnEffect(PackedScene? scene, Vector3 point)
    {
        if (!_effectsEnabled || scene == null || _maxEffects <= 0)
            return;

        // Предел: живые вспышки и те, что ждут удаления в конце кадра, вместе. Сверх предела новая вспышка
        // пропускается, а не вытесняет старую: так узлов вспышек в одном кадре не больше _maxEffects, сколько бы
        // ударов в нём ни пришло (вытеснение через QueueFree удаляет старую только в конце кадра).
        PruneDead();
        if (_effects.Count >= _maxEffects)
            return;

        // Вспышка удаляет себя сама: её сигнал finished подключён к queue_free в её же сцене.
        // Положение — до добавления в дерево: частицы вылетают при входе в дерево из того места, где узел стоит.
        var effect = scene.Instantiate<Node3D>();
        effect.Position = ToLocal(point);
        AddChild(effect);
        _effects.Add(effect);
    }

    private void PruneDead()
    {
        // RemoveAll с условием — как std::erase_if в C++20.
        _numbers.RemoveAll(n => !IsInstanceValid(n) || n.IsQueuedForDeletion());
        // Вспышки, ждущие удаления, остаются в списке до настоящего удаления: они ещё узлы дерева и идут в предел.
        _effects.RemoveAll(e => !IsInstanceValid(e));
    }

    // В списках — все надписи и вспышки в дереве, кроме надписей, которые удалили себя сами и уже выброшены из списка
    // (PruneDead): такие удаляются в конце этого же кадра и не рисуются. Вспышка, ждущая удаления, остаётся в списке
    // до настоящего удаления, поэтому вынимается из дерева вместе с живыми. Повторный QueueFree безопасен.
    private void ClearNumbers()
    {
        foreach (DamageNumber number in _numbers)
            Discard(number);
        _numbers.Clear();
    }

    private void ClearEffects()
    {
        foreach (Node3D effect in _effects)
            Discard(effect);
        _effects.Clear();
    }

    // Узел вынимается из дерева сразу (RemoveChild) и удаляется в конце кадра (QueueFree), как в очистке мира потока
    // комнат. Только QueueFree оставил бы его в дереве до конца кадра: списки уже пусты, предел вспышек считает с нуля,
    // и в одном кадре узлов вспышек было бы до двух пределов. Все надписи и вспышки — дети этого узла (AddChild в
    // ShowNumber и SpawnEffect).
    private void Discard(Node node)
    {
        if (!IsInstanceValid(node))
            return;
        RemoveChild(node);
        node.QueueFree();
    }
}
