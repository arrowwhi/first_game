---
tags: [класс]
---

# HeroCombatRelay

Пересылка сигналов оружия и щита героя в события боя захода. Обычный класс C# `Game.Abilities.HeroCombatRelay` (не узел), файл `features/abilities/HeroCombatRelay.cs`. Как устроено: [[События боя захода]].

| Сигнал | Событие [[RunCombatEvents]] |
|---|---|
| `Weapon.HitLanded` | `WeaponHit` («при попадании оружием») |
| `Weapon.ProjectileSpawned` | `ProjectileLaunched` («снаряд выпущен») |
| `MagicWeapon.StrikePlaced` | `StrikePlaced` («удар по площади поставлен») |
| `Shield.Blocked` | `Blocked` («при блоке»; тип оружия 0 → null) |

- `Connect(Hero hero, RunCombatEvents events)` — подписаться на героя (`WeaponsChanged`, `Ready`), его щит и оружие в обоих слотах. Уже подключён — сначала отключается.
- `Disconnect()` — снять все подписки; удалённые узлы пропускаются.
- Переподписка по `Hero.WeaponsChanged`: новое оружие в слоте подписывается, удалённое выбрасывается из словаря. Прежнее оружие остаётся подписанным, пока его не удалили: стрела, выпущенная до смены оружия, долетает и даёт «при попадании оружием».
- `Hero.Ready`: заход подключается в своём `_EnterTree`, а стартовое оружие герой создаёт в `_Ready` без `WeaponsChanged`; сигнал `Ready` догоняет его.
- Обработчики — лямбды с захватом оружия (как лямбда C++ с захватом по значению), хранятся в словаре, чтобы снять их тем же делегатом.

Владеет [[RunController]]: поле `_combatRelay`, `Connect` в `_EnterTree` рядом с подпиской на `Hero.ShotFired`, `Disconnect` в `_ExitTree`. Тестовая сцена [[AbilityTest]] без захода подключает свой.
