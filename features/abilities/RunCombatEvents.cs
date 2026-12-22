using System;
using Game.Weapons;

namespace Game.Abilities;

/// <summary>
/// События боя одного захода — точки расширения для способностей («при выстреле», позже «при убийстве»,
/// «при блоке»). Обычный объект C#, не узел. Создаёт его RunController на старте захода и раздаёт через Setup
/// (CLAUDE.md, «Автозагрузки», п. 4): глобальной шины нет, события живут и умирают вместе с заходом.
/// Тип лежит в abilities/, потому что abilities левее run: способности подписываются, заход вызывает Raise*.
/// Сейчас здесь только то, что нужно трём первым способностям.
/// </summary>
public sealed class RunCombatEvents
{
    /// <summary>
    /// Герой выстрелил обычной атакой: оружие (по нему тип и доступ к дополнительному выстрелу) и снаряд
    /// сразу после запуска (позиция — точка вылета, Direction — направление). Дополнительные снаряды сюда не приходят.
    /// </summary>
    // event — список обработчиков (как std::vector<std::function<...>>), вызвать который может только этот класс.
    public event Action<Weapon, Projectile>? ShotFired;

    /// <summary>Разослать «при выстреле». Зовёт RunController по сигналу Hero.ShotFired.</summary>
    public void RaiseShotFired(Weapon weapon, Projectile projectile) => ShotFired?.Invoke(weapon, projectile);
}
