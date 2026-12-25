using System.Collections.Generic;
using Game.Core.Combat;
using Game.Player;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Пересылка сигналов оружия и щита героя в события боя захода (<see cref="RunCombatEvents"/>):
/// Weapon.HitLanded → «при попадании оружием», Weapon.ProjectileSpawned → «снаряд выпущен»,
/// MagicWeapon.StrikePlaced и MeleeWeapon.StrikePlaced → «удар по площади поставлен», MeleeWeapon.SwingReleased →
/// «взмах», Shield.Blocked → «при блоке»; шаг 13: DodgeRoll.Started →
/// «перекат начался», Barrier.Raised / Absorbed / Ended(разбит) → «барьер поднят / поглотил / разбит».
/// Обычный объект C#, не узел. Владеет им заход (RunController): подключает в _EnterTree рядом с подпиской
/// на Hero.ShotFired и отключает в _ExitTree. Тестовые сцены без захода делают то же сами.
/// </summary>
/// <remarks>
/// Подписка на каждое оружие в слотах героя и переподписка по Hero.WeaponsChanged. Прежнее оружие остаётся
/// подписанным, пока его не удалили: стрела, выпущенная до смены, долетает и даёт «при попадании оружием»
/// (как Hero.DamageDealt). Обработчики — лямбды не узла, движок сам их не снимет, поэтому <see cref="Disconnect"/>
/// обязателен.
/// </remarks>
public sealed class HeroCombatRelay
{
    // Обработчики сигналов одного оружия: снимаются тем же делегатом (-=). record — класс с конструктором из скобок.
    private sealed record WeaponHooks(
        Weapon.HitLandedEventHandler Hit,
        Weapon.ProjectileSpawnedEventHandler Spawned,
        MagicWeapon.StrikePlacedEventHandler? Strike,
        MeleeWeapon.StrikePlacedEventHandler? CircularStrike,
        MeleeWeapon.SwingReleasedEventHandler? Swing);

    private readonly Dictionary<Weapon, WeaponHooks> _weaponHooks = new();
    private Hero? _hero;
    private RunCombatEvents? _events;

    /// <summary>Подключён к герою.</summary>
    public bool IsConnected => _hero != null;

    /// <summary>Подписаться на героя, его щит и оружие в слотах. Уже подключён — сначала отключается.</summary>
    public void Connect(Hero hero, RunCombatEvents events)
    {
        Disconnect();
        if (!GodotObject.IsInstanceValid(hero))
            return;
        _hero = hero;
        _events = events;
        hero.WeaponsChanged += HookWeapons;
        // Заход подключается в своём _EnterTree, а стартовое оружие герой создаёт в _Ready без WeaponsChanged:
        // сигнал Ready (после _Ready) догоняет его. Щит — [Export] героя, он задан уже при создании сцены.
        hero.Ready += HookWeapons;
        hero.Shield.Blocked += OnShieldBlocked;
        // Перекат и барьер — [Export] героя, как щит: есть всегда, работает тот, что задан приёмом класса.
        hero.DodgeRoll.Started += OnDodgeStarted;
        hero.Barrier.Raised += OnBarrierRaised;
        hero.Barrier.Absorbed += OnBarrierAbsorbed;
        hero.Barrier.Ended += OnBarrierEnded;
        HookWeapons();
    }

    /// <summary>Снять все подписки. Удалённые узлы пропускаются. Без подключения ничего не делает.</summary>
    public void Disconnect()
    {
        // Удалённый объект движка отписки не примет: проверяем, что он ещё жив.
        if (_hero != null && GodotObject.IsInstanceValid(_hero))
        {
            _hero.WeaponsChanged -= HookWeapons;
            _hero.Ready -= HookWeapons;
            if (GodotObject.IsInstanceValid(_hero.Shield))
                _hero.Shield.Blocked -= OnShieldBlocked;
            if (GodotObject.IsInstanceValid(_hero.DodgeRoll))
                _hero.DodgeRoll.Started -= OnDodgeStarted;
            if (GodotObject.IsInstanceValid(_hero.Barrier))
            {
                _hero.Barrier.Raised -= OnBarrierRaised;
                _hero.Barrier.Absorbed -= OnBarrierAbsorbed;
                _hero.Barrier.Ended -= OnBarrierEnded;
            }
        }
        foreach ((Weapon weapon, WeaponHooks hooks) in _weaponHooks)
        {
            if (GodotObject.IsInstanceValid(weapon))
                Unhook(weapon, hooks);
        }
        _weaponHooks.Clear();
        _hero = null;
        _events = null;
    }

    // Подписаться на оружие в слотах, на которое ещё не подписаны; удалённое выбросить из словаря.
    private void HookWeapons()
    {
        if (_hero == null || _events == null || !GodotObject.IsInstanceValid(_hero))
            return;

        var gone = new List<Weapon>();
        foreach (Weapon weapon in _weaponHooks.Keys)
        {
            if (!GodotObject.IsInstanceValid(weapon))
                gone.Add(weapon);
        }
        foreach (Weapon weapon in gone)
            _weaponHooks.Remove(weapon);

        for (int i = 0; i < Hero.SlotCount; i++)
        {
            if (_hero.GetWeapon(i) is Weapon weapon && !_weaponHooks.ContainsKey(weapon))
                _weaponHooks[weapon] = Hook(weapon, _events);
        }
    }

    // Лямбды помнят своё оружие (замыкание — как лямбда C++ с захватом по значению): событие получает, чьё оно.
    private static WeaponHooks Hook(Weapon weapon, RunCombatEvents events)
    {
        Weapon.HitLandedEventHandler hit = (target, damage, isCritical) => events.RaiseWeaponHit(weapon, target, damage, isCritical);
        Weapon.ProjectileSpawnedEventHandler spawned = projectile => events.RaiseProjectileLaunched(weapon, projectile);
        weapon.HitLanded += hit;
        weapon.ProjectileSpawned += spawned;

        MagicWeapon.StrikePlacedEventHandler? strike = null;
        if (weapon is MagicWeapon magic)
        {
            strike = placed => events.RaiseStrikePlaced(weapon, placed);
            magic.StrikePlaced += strike;
        }

        MeleeWeapon.StrikePlacedEventHandler? circular = null;
        MeleeWeapon.SwingReleasedEventHandler? swing = null;
        if (weapon is MeleeWeapon melee)
        {
            circular = placed => events.RaiseStrikePlaced(weapon, placed);
            swing = () => events.RaiseMeleeSwung(melee);
            melee.StrikePlaced += circular;
            melee.SwingReleased += swing;
        }
        return new WeaponHooks(hit, spawned, strike, circular, swing);
    }

    private static void Unhook(Weapon weapon, WeaponHooks hooks)
    {
        weapon.HitLanded -= hooks.Hit;
        weapon.ProjectileSpawned -= hooks.Spawned;
        if (hooks.Strike != null && weapon is MagicWeapon magic)
            magic.StrikePlaced -= hooks.Strike;
        if (weapon is MeleeWeapon melee)
        {
            melee.StrikePlaced -= hooks.CircularStrike;
            melee.SwingReleased -= hooks.Swing;
        }
    }

    private void OnDodgeStarted(Vector3 direction)
    {
        if (_hero != null && GodotObject.IsInstanceValid(_hero))
            _events?.RaiseDodgeStarted(_hero.GlobalPosition, direction);
    }

    private void OnBarrierRaised(float capacity) => _events?.RaiseBarrierRaised(capacity);

    private void OnBarrierAbsorbed(float absorbed, float left, Vector3 sourcePosition) =>
        _events?.RaiseBarrierAbsorbed(absorbed, left, sourcePosition);

    // Истечение времени — не событие боя: разослать только «разбит».
    private void OnBarrierEnded(bool broken)
    {
        if (broken)
            _events?.RaiseBarrierBroken();
    }

    // Тип оружия в сигнале щита — число, 0 — неизвестен.
    private void OnShieldBlocked(float absorbed, Vector3 sourcePosition, StatsComponent? attacker, int weaponType) =>
        _events?.RaiseBlocked(absorbed, sourcePosition, attacker, weaponType == 0 ? null : (WeaponType)weaponType);
}
