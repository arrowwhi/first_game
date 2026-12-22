---
tags: [модель, ресурс]
---

# ShieldBlockMoveDef

Приём воина на ПКМ: блок щитом ([[Блок щитом]]). Наследник [[HeroMoveDef]], файл `shared/moves/ShieldBlockMoveDef.cs`, экземпляр `data/moves/shield_block.tres` («Блок щитом»).

Своих чисел нет: угол блока, восстановление и бег берутся из щита-предмета ([[ShieldDef]] его базы), прочность — из характеристики `ShieldDurability`. Ресурс только разрешает щит: `Hero.SetupMove` ставит `Shield.ClassAllows = true` ([[Приёмы на ПКМ]]). [[ItemDataCheck]] проверяет, что этот приём стоит ровно у классов со слотом щита.
