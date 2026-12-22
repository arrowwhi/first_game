---
tags: [модель]
---

# HitSource

Откуда пришёл удар. Запись слоя Godot `Game.Shared.HitSource`, файл `shared/components/HitSource.cs`:

```csharp
public readonly record struct HitSource(Vector3 Position, StatsComponent? Attacker = null, WeaponType? WeaponType = null);
```

`readonly record struct` — неизменяемая структура-значение с готовым сравнением по полям, как `struct` в C++ с `const`-полями и `operator==`.

| Поле | Смысл |
|---|---|
| `Position` | место источника удара (по нему щит решает, спереди ли удар) |
| `Attacker` | характеристики атакующего ([[StatsComponent]]); null — неизвестен (мишень, отладка) |
| `WeaponType` | тип оружия атакующего ([[WeaponType]]); null — неизвестен |

[[HitboxComponent]] заполняет запись своими `AttackerStats` и `WeaponType` и передаёт в `HurtboxComponent.TakeHitFrom`, та — в `IHitGuard.FilterHit` ([[IHitGuard]]). Щит ([[Shield]]) по ней шлёт `Blocked` с атакующим, а [[ShieldThornsEffect]] находит по `Attacker` врага, которому вернуть урон ([[Шипы на щите]]). Старые вызовы с одной точкой (`TakeHit`, `TakeHitDetailed`) создают запись без атакующего.
