---
tags: [класс, отладка, данные]
---

# AdminEnemyRules

Правила чисел врага для админки данных. Статический класс `Game.DevTools.AdminEnemyRules`, файл `features/dev_tools/admin/AdminEnemyRules.cs`. Его зовёт [[AdminValidator]] для каждого записываемого `EnemyDef` и наследника.

Зачем отдельно: у `EnemyDef` нет `ToSpec()`, конструкторы записей Core его числа не проверяют, а записанный враг сразу попадает в следующий заход (`CacheMode.Replace`).

`Check(enemy, label)` возвращает список ошибок:

1. `BuildStatRules()` строится без исключения; по этим правилам и основным характеристикам врага (как в `Enemy` при появлении) здоровье `MaxHealth` больше нуля.
2. По имени поля, у любого наследника, где поле есть:
   - перезарядки (`*Cooldown*`: `AttackCooldown`, `DashCooldown`, `AreaCooldown`, `SummonCooldown…`) больше нуля;
   - доля (`*Fraction`, `EnragedHealthFraction`) от 0 до 1;
   - время, скорость, урон, дальность, радиус (в имени `Time`, `Duration`, `Windup`, `Delay`, `Recovery`, `Interval`, `Pause`, `Gap`, `Speed`, `Damage`, `Range`, `Radius`), основные характеристики, броня, целые количества (`*Count*`) не меньше нуля.
3. Пары: `MinRange ≤ PreferredRange ≤ AttackRange`, если `PreferredRange` больше нуля (ноль выключает отход), `DashMinRange ≤ DashMaxRange`, `AttackRange ≤ ProjectileRange`.

Проверка по имени, а не по типу: новое поле с привычным именем у нового врага проверится без правки админки. Не проверяется то, что требует игры: попадёт ли враг с такими числами по герою, успеет ли анимация за временем удара.

Связи: [[AdminValidator]], [[Админка данных]].
