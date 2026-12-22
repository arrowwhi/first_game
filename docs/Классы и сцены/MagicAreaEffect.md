---
tags: [класс]
---

# MagicAreaEffect

Эффект способности ([[MagicAreaDef]]). Класс `Game.Abilities.MagicAreaEffect`, файл `features/abilities/magic/MagicAreaEffect.cs`. Как работает: [[Увеличенная площадь]]. Схема: [[Схема способностей]].

Наследник [[WeaponAbilityEffect]]. Две части:

- **Удар по площади.** `MagicWeapon.AreaRadiusScale` = 1 + доля × взятия на посохах героя в обоих слотах; переставляется по `Hero.WeaponsChanged`, при отключении — 1.
- **Наводящийся снаряд.** Подписан на «снаряд выпущен»: снаряду посоха формы `Homing`, который в руках, подписывается на его `Hit`. Попадание — взрыв [[AreaStrike]] (`BurstScene`) в точке цели: радиус `BurstRadiusPerTake × взятия`, урон `урон посоха × BurstDamageFactor` (на момент выстрела), тип Magic, атакующий — герой. Взрыв идёт не через оружие: «при попадании оружием» и цепную молнию он не даёт.

Открытые числа: `AreaScale`, `BurstRadius`, `BurstCount`.
