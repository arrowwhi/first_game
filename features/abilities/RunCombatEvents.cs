using System;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// События боя одного захода — точки расширения для способностей («при выстреле», «при убийстве»).
/// Обычный объект C#, не узел. Создаёт его RunController на старте захода и раздаёт через Setup
/// (CLAUDE.md, «Автозагрузки», п. 4): глобальной шины нет, события живут и умирают вместе с заходом.
/// Тип лежит в abilities/, потому что abilities левее run: способности подписываются, заход вызывает Raise*.
/// Событие добавляется, когда у него появляется слушатель: «при блоке» (шипы на щите) пока только в плане.
/// </summary>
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

    /// <summary>Разослать «при выстреле». Зовёт RunController по сигналу Hero.ShotFired.</summary>
    public void RaiseShotFired(Weapon weapon, Projectile projectile) => ShotFired?.Invoke(weapon, projectile);

    /// <summary>Разослать «при убийстве». Зовёт RunController при смерти врага захода, рядом с сигналом EnemyDied.</summary>
    public void RaiseEnemyKilled(string enemyId, Vector3 position) => EnemyKilled?.Invoke(enemyId, position);
}
