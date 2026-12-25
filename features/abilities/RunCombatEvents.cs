using System;
using Game.Core.Combat;
using Game.Shared;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// События боя одного захода — точки расширения для способностей («при выстреле», «при убийстве», «при блоке»,
/// «при попадании оружием», «снаряд выпущен», «удар по площади поставлен») и звука (шаг 13: перекат начался,
/// барьер поднят, поглотил, разбит). Обычный объект C#, не узел.
/// Создаёт его RunController на старте захода и раздаёт через Setup (CLAUDE.md, «Автозагрузки», п. 4): глобальной
/// шины нет, события живут и умирают вместе с заходом. Тип лежит в abilities/, потому что abilities левее run:
/// способности подписываются, а Raise* зовёт заход.
/// </summary>
/// <remarks>
/// Кто поднимает: все события — RunController, один источник (тестовые сцены без захода — сами). «При выстреле»
/// и «при убийстве» он пересылает своими обработчиками, события оружия и щита (<see cref="WeaponHit"/>,
/// <see cref="ProjectileLaunched"/>, <see cref="StrikePlaced"/>, <see cref="Blocked"/>) и приёмов на ПКМ
/// (<see cref="DodgeStarted"/>, <see cref="BarrierRaised"/>, <see cref="BarrierAbsorbed"/>, <see cref="BarrierBroken"/>) —
/// через <see cref="HeroCombatRelay"/>, подписанный на сигналы оружия, щита, переката и барьера героя. Событие добавляется, когда у него
/// появляется слушатель.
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
    /// Оружие героя поставило удар по площади, до срабатывания: посох обычной атакой (MagicWeapon.StrikePlaced) или
    /// оружие ближнего боя — круговой удар таланта (MeleeWeapon.StrikePlaced). Слушатели — цепная молния (только
    /// посох), «Сбить с ног» (только ближний бой), звук.
    /// </summary>
    public event Action<Weapon, AreaStrike>? StrikePlaced;

    /// <summary>
    /// Взмах оружием ближнего боя дошёл до удара (MeleeWeapon.SwingReleased), попал он или нет. Прерванный замах
    /// не приходит. Слушатель — «Круговой удар».
    /// </summary>
    public event Action<MeleeWeapon>? MeleeSwung;

    /// <summary>
    /// Щит героя принял удар (Shield.Blocked): сколько поглощено, откуда удар, характеристики атакующего (null —
    /// неизвестен) и тип его оружия (null — неизвестен). Неблокируемый удар по площади сюда не приходит.
    /// Слушатель — шипы на щите.
    /// </summary>
    public event Action<float, Vector3, StatsComponent?, WeaponType?>? Blocked;

    // ---------- Приёмы на ПКМ (шаг 13) ----------

    /// <summary>Герой начал перекат (DodgeRoll.Started): откуда и куда (направление длины 1). Слушатель — звук.</summary>
    public event Action<Vector3, Vector3>? DodgeStarted;

    /// <summary>Герой поднял барьер (Barrier.Raised): предел поглощения. Слушатель — звук.</summary>
    public event Action<float>? BarrierRaised;

    /// <summary>
    /// Барьер принял удар (Barrier.Absorbed): сколько поглощено, сколько предела осталось (0 — этот удар его разбил,
    /// следом придёт <see cref="BarrierBroken"/>) и откуда удар. Не путать с <see cref="Blocked"/>: шипы на щите
    /// барьер не слушают. Слушатель — звук.
    /// </summary>
    public event Action<float, float, Vector3>? BarrierAbsorbed;

    /// <summary>Барьер разбит: удар исчерпал предел (Barrier.Ended с true). Истечение времени сюда не приходит.</summary>
    public event Action? BarrierBroken;

    /// <summary>Разослать «при выстреле». Зовёт RunController по сигналу Hero.ShotFired.</summary>
    public void RaiseShotFired(Weapon weapon, Projectile projectile) => ShotFired?.Invoke(weapon, projectile);

    /// <summary>Разослать «при убийстве». Зовёт RunController при смерти врага захода, рядом с сигналом EnemyDied.</summary>
    public void RaiseEnemyKilled(string enemyId, Vector3 position) => EnemyKilled?.Invoke(enemyId, position);

    /// <summary>Разослать «при попадании оружием». Зовёт HeroCombatRelay по Weapon.HitLanded.</summary>
    public void RaiseWeaponHit(Weapon weapon, HurtboxComponent target, float damage, bool isCritical) =>
        WeaponHit?.Invoke(weapon, target, damage, isCritical);

    /// <summary>Разослать «снаряд выпущен». Зовёт HeroCombatRelay по Weapon.ProjectileSpawned.</summary>
    public void RaiseProjectileLaunched(Weapon weapon, Projectile projectile) => ProjectileLaunched?.Invoke(weapon, projectile);

    /// <summary>Разослать «взмах». Зовёт HeroCombatRelay по MeleeWeapon.SwingReleased.</summary>
    public void RaiseMeleeSwung(MeleeWeapon weapon) => MeleeSwung?.Invoke(weapon);

    /// <summary>Разослать «удар по площади поставлен». Зовёт HeroCombatRelay по StrikePlaced оружия.</summary>
    public void RaiseStrikePlaced(Weapon weapon, AreaStrike strike) => StrikePlaced?.Invoke(weapon, strike);

    /// <summary>Разослать «при блоке». Зовёт HeroCombatRelay по Shield.Blocked.</summary>
    public void RaiseBlocked(float absorbed, Vector3 sourcePosition, StatsComponent? attacker, WeaponType? weaponType) =>
        Blocked?.Invoke(absorbed, sourcePosition, attacker, weaponType);

    /// <summary>Разослать «перекат начался». Зовёт HeroCombatRelay по DodgeRoll.Started.</summary>
    public void RaiseDodgeStarted(Vector3 position, Vector3 direction) => DodgeStarted?.Invoke(position, direction);

    /// <summary>Разослать «барьер поднят». Зовёт HeroCombatRelay по Barrier.Raised.</summary>
    public void RaiseBarrierRaised(float capacity) => BarrierRaised?.Invoke(capacity);

    /// <summary>Разослать «барьер поглотил». Зовёт HeroCombatRelay по Barrier.Absorbed.</summary>
    public void RaiseBarrierAbsorbed(float absorbed, float left, Vector3 sourcePosition) =>
        BarrierAbsorbed?.Invoke(absorbed, left, sourcePosition);

    /// <summary>Разослать «барьер разбит». Зовёт HeroCombatRelay по Barrier.Ended с true.</summary>
    public void RaiseBarrierBroken() => BarrierBroken?.Invoke();
}
