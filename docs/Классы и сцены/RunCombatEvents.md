---
tags: [класс]
---

# RunCombatEvents

События боя одного захода — точки расширения для способностей и звука. Обычный класс C# `Game.Abilities.RunCombatEvents` (не узел), файл `features/abilities/RunCombatEvents.cs`. Как устроено: [[События боя захода]].

```csharp
public sealed class RunCombatEvents
{
    public event Action<Weapon, Projectile>? ShotFired;
    public event Action<string, Vector3>? EnemyKilled;
    public event Action<Weapon, HurtboxComponent, float, bool>? WeaponHit;
    public event Action<Weapon, Projectile>? ProjectileLaunched;
    public event Action<Weapon, AreaStrike>? StrikePlaced;
    public event Action<float, Vector3, StatsComponent?, WeaponType?>? Blocked;
    public event Action<Vector3, Vector3>? DodgeStarted;          // шаг 13
    public event Action<float>? BarrierRaised;
    public event Action<float, float, Vector3>? BarrierAbsorbed;
    public event Action? BarrierBroken;
    // и по Raise* на каждое
}
```

| Член | Смысл |
|---|---|
| `ShotFired` | герой выстрелил обычной атакой: оружие ([[Weapon]], по нему тип и доступ к дополнительному выстрелу) и снаряд ([[Projectile]]) сразу после запуска. Дополнительные снаряды сюда не приходят |
| `RaiseShotFired` | разослать «при выстреле»; зовёт [[RunController]] по сигналу `Hero.ShotFired` |
| `EnemyKilled` | умер враг захода: `EnemyDef.Id` (пусто, если не задан) и место смерти. Один раз на врага, кто бы его ни убил; приходит и после поражения |
| `RaiseEnemyKilled` | разослать «при убийстве»; зовёт [[RunController]] при смерти врага, сразу после своего сигнала `EnemyDied` |
| `WeaponHit` | «при попадании оружием»: оружие героя, задетая зона, урон, крит. На каждое попадание удара или снаряда оружия (`Weapon.HitLanded`) |
| `ProjectileLaunched` | «снаряд выпущен»: любой снаряд оружия героя сразу после запуска, в том числе дополнительный (`Weapon.ProjectileSpawned`) |
| `StrikePlaced` | «удар по площади поставлен»: посох поставил [[AreaStrike]] (`MagicWeapon.StrikePlaced`) или меч воина — круговой удар (`MeleeWeapon.StrikePlaced`) |
| `MeleeSwung` | «взмах»: удар ближнего боя пошёл, попал он или нет (`MeleeWeapon.SwingReleased`) |
| `Blocked` | «при блоке»: щит героя принял удар — поглощено, откуда, характеристики атакующего, тип его оружия (`Shield.Blocked`) |
| `DodgeStarted` | «перекат начался» (шаг 13): где стоял герой и направление длины 1 (`DodgeRoll.Started`, [[Перекат]]) |
| `BarrierRaised` | «барьер поднят»: предел поглощения (`Barrier.Raised`, [[Барьер]]) |
| `BarrierAbsorbed` | «барьер принял удар»: поглощено, остаток предела (0 — этот удар барьер разбил), откуда удар (`Barrier.Absorbed`). Это не «при блоке»: шипы на щите его не слушают |
| `BarrierBroken` | «барьер разбит»: удар исчерпал предел (`Barrier.Ended(true)`). Истечение времени сюда не приходит |

Все, кроме первых двух, поднимает [[HeroCombatRelay]], которым владеет [[RunController]]. Четыре события приёмов на ПКМ слушает только звук захода [[RunSounds]].

`event` в C# — список обработчиков, как `std::vector<std::function<...>>`, вызвать который может только сам класс.

Событие добавляется вместе со способностью, которая его слушает.

## Кто создаёт и кто слушает

- Создаёт [[RunController]] (поле, живёт столько же, сколько он) и передаёт в `RunAbilitiesController.Setup`. В тестовой сцене [[AbilityTest]] его создаёт сама сцена.
- Слушают эффекты способностей, пока подключены: [[SplitArrowEffect]] — «при выстреле» ([[Раздвоение стрелы]]), [[HealOnKillEffect]] — «при убийстве» ([[HealOnKillDef]]), [[KnockbackEffect]] — «при попадании оружием», [[PierceEffect]], [[RicochetEffect]], [[MagicAreaEffect]] и [[ChainLightningEffect]] — «снаряд выпущен», [[ChainLightningEffect]] — «удар по площади поставлен», [[ShieldThornsEffect]] — «при блоке».

Тип лежит в `features/abilities/`, а не в `run/`: способности левее захода в порядке фич (`CLAUDE.md`, правило зависимостей 3), им нужно на него подписаться.
