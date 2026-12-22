---
tags: [модель, ресурс]
---

# MeleeWeaponDef

Описание оружия ближнего боя. Класс ресурса `Game.Weapons.MeleeWeaponDef : WeaponDef`, файл `features/weapons/melee/MeleeWeaponDef.cs`, помечен `[GlobalClass]`. К общим полям [[WeaponDef]] добавляет тайминги замаха. Читает [[MeleeWeapon]] в `Setup`.

## Поля

| Поле | По умолчанию | Смысл |
|---|---|---|
| `WindupTime` | 0,1 с | от начала замаха до включения зоны атаки |
| `ActiveTime` | 0,15 с | сколько зона атаки остаётся включённой |
| `SwingDuration` | 0,5 с | полная длина замаха; по её истечении приходит `AttackEnded` |

Все времена — при скорости атаки владельца 1. Задержка между началами ударов отдельно не задаётся: это `1 / AttackSpeed` из [[WeaponDef]]. Допустимо `WindupTime + ActiveTime ≤ SwingDuration`; нарушение `MeleeWeapon.Setup` сообщает предупреждением.

## Экземпляр

`data/weapons/sword.tres` (`Id` `sword`): `WindupTime` 0,1, `ActiveTime` 0,15, `SwingDuration` 0,5, общие поля — в [[WeaponDef]]. Как эти времена ложатся на клип удара: [[Удар мечом]].

## Связи

- Базовый ресурс: [[WeaponDef]].
- Узел: [[MeleeWeapon]].
