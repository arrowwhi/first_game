using System;
using Game.Core.Combat;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// События боя одного захода — точки расширения для способностей («при выстреле», «при убийстве», «при блоке»,
/// «при попадании оружием», «снаряд выпущен», «удар по площади поставлен»). Обычный объект C#, не узел.
/// Создаёт его RunController на старте захода и раздаёт через Setup (CLAUDE.md, «Автозагрузки», п. 4): глобальной
/// шины нет, события живут и умирают вместе с заходом. Тип лежит в abilities/, потому что abilities левее run:
/// способности подписываются, а Raise* зовут заход и контроллер способностей.
/// </summary>
/// <remarks>
/// Кто поднимает: «при выстреле» и «при убийстве» — RunController (тестовые сцены — сами). События оружия и щита
/// (<see cref="WeaponHit"/>, <see cref="ProjectileLaunched"/>, <see cref="StrikePlaced"/>, <see cref="Blocked"/>)
/// поднимает <see cref="RunAbilitiesController"/>: он получает героя в Setup и подписан на сигналы его оружия
/// и щита (вниз по дереву через ссылку, без GetParent). Событие добавляется, когда у него появляется слушатель.
/// </remarks>
public sealed class RunCombatEvents
{
    /// <summary>
    /// Герой выстрелил обычной атакой: оружие (по нему тип и доступ к дополнительному выстрелу) и снаряд
    /// сразу после запуска (позиция — точка вылета, Direction — направление). Дополнительные снаряды сюда не приходят.
    /// </summary>
    // event — список обработчиков (как std::vector<std::function<...>>), вызвать который может только этот класс.
    public event Action<Weapon, Projectile>? ShotFired;

    /// <summary>
    /// Умер враг захода: его EnemyDef.Id (пусто, если Def не задан) и место смерти. Один раз на врага, кто бы его
    /// ни убил; приходит и после поражения. Слушатель — лечение за убийство.
    /// </summary>
    public event Action<string, Vector3>? EnemyKilled;

    /// <summary>
    /// Оружие героя нанесло урон (Weapon.HitLanded): оружие, цель, сколько снято, был ли крит. Любое оружие героя,
    /// в руках оно или нет (стрела долетела после смены): в руках ли, слушатель проверяет сам. Урон способностей
    /// (огненный шар, ледяная волна, вихрь, цепь молнии) сюда не приходит — он идёт не через оружие.
    /// Слушатель — отбрасывание.
    /// </summary>
    public event Action<Weapon, HurtboxComponent, float, bool>? WeaponHit;

    /// <summary>
    /// Оружие героя выпустило любой снаряд (Weapon.ProjectileSpawned): обычный и дополнительный (вторая стрела
    /// раздвоения), сразу после запуска. Слушатели — пробивание, рикошет, увеличенная площадь, цепная молния.
    /// </summary>
    public event Action<Weapon, Projectile>? ProjectileLaunched;

    /// <summary>
    /// Магическое оружие героя поставило удар по площади обычной атакой (MagicWeapon.StrikePlaced), до срабатывания.
    /// Слушатель — цепная молния (одна цепь на удар).
    /// </summary>
    public event Action<Weapon, AreaStrike>? StrikePlaced;

    /// <summary>
    /// Щит героя принял удар (Shield.Blocked): сколько поглощено, откуда удар, характеристики атакующего (null —
    /// неизвестен) и тип его оружия (null — неизвестен). Неблокируемый удар по площади сюда не приходит.
    /// Слушатель — шипы на щите.
    /// </summary>
    public event Action<float, Vector3, StatsComponent?, WeaponType?>? Blocked;

    /// <summary>Разослать «при выстреле». Зовёт RunController по сигналу Hero.ShotFired.</summary>
    public void RaiseShotFired(Weapon weapon, Projectile projectile) => ShotFired?.Invoke(weapon, projectile);

    /// <summary>Разослать «при убийстве». Зовёт RunController при смерти врага захода, рядом с сигналом EnemyDied.</summary>
    public void RaiseEnemyKilled(string enemyId, Vector3 position) => EnemyKilled?.Invoke(enemyId, position);

    /// <summary>Разослать «при попадании оружием». Зовёт RunAbilitiesController по Weapon.HitLanded.</summary>
    public void RaiseWeaponHit(Weapon weapon, HurtboxComponent target, float damage, bool isCritical) =>
        WeaponHit?.Invoke(weapon, target, damage, isCritical);

    /// <summary>Разослать «снаряд выпущен». Зовёт RunAbilitiesController по Weapon.ProjectileSpawned.</summary>
    public void RaiseProjectileLaunched(Weapon weapon, Projectile projectile) => ProjectileLaunched?.Invoke(weapon, projectile);

    /// <summary>Разослать «удар по площади поставлен». Зовёт RunAbilitiesController по MagicWeapon.StrikePlaced.</summary>
    public void RaiseStrikePlaced(Weapon weapon, AreaStrike strike) => StrikePlaced?.Invoke(weapon, strike);

    /// <summary>Разослать «при блоке». Зовёт RunAbilitiesController по Shield.Blocked.</summary>
    public void RaiseBlocked(float absorbed, Vector3 sourcePosition, StatsComponent? attacker, WeaponType? weaponType) =>
        Blocked?.Invoke(absorbed, sourcePosition, attacker, weaponType);
}
