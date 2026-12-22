---
tags: [класс]
---

# WeaponAbilityEffect

Общая основа эффектов способностей оружия. Абстрактный класс `Game.Abilities.WeaponAbilityEffect : AbilityEffect`, файл `features/abilities/WeaponAbilityEffect.cs`. Схема: [[Схема способностей]].

| Член | Смысл |
|---|---|
| `bool IsWielded(Weapon? weapon)` | оружие живо, сейчас в руках героя (`Hero.Weapon`) и его тип совпадает с привязкой способности (`Def.Weapon`). Правило «эффект действует, только если оружие его типа в руках в момент события» |
| `void ForEachHeroWeapon<TWeapon>(Action<TWeapon>)` | пройти по оружию нужного класса в обоих слотах героя (для множителей, которые ставятся заранее: [[WideSwingEffect]], [[MagicAreaEffect]]) |
| `Enemy? FindEnemy(StatsComponent? stats)` | живой враг из группы `enemies` с этими характеристиками; null — не враг (мишень) или мёртв. Так [[KnockbackEffect]] и [[ShieldThornsEffect]] находят врага по зоне получения урона или по [[HitSource]] |
| `HurtboxComponent? HurtboxOf(Node owner)` | первая дочерняя зона получения урона узла; null — нет. Через неё [[ShieldThornsEffect]] наносит урон как удар без реакции (с `HitResolved` и цифрой, без `HitTaken`) |

Отбор при выборе (не предлагать способность без оружия её типа) делает Core ([[Выбор способности]]); `IsWielded` отвечает за другое — оружие могли сменить после взятия.

Наследники: [[WideSwingEffect]], [[KnockbackEffect]], [[ShieldThornsEffect]], [[PierceEffect]], [[RicochetEffect]], [[MagicAreaEffect]], [[ChainLightningEffect]].
