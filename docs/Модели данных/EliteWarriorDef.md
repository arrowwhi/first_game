---
tags: [модель, ресурс]
---

# EliteWarriorDef

Числа усиленного воина. Класс ресурса `Game.Enemies.EliteWarriorDef : EnemyDef, IDashDef`, файл `features/enemies/elite/EliteWarriorDef.cs`, `[GlobalClass]`. Всё из [[EnemyDef]] плюс числа рывка ([[IDashDef]]) в группе инспектора «Рывок». Экземпляр — `data/enemies/elite_warrior.tres`, его читает сцена [[EliteWarrior]].

| Поле | В `elite_warrior.tres` | По умолчанию |
|---|---|---|
| `DashWindup` | 0,9 с | 0,9 |
| `DashSpeed` | 14 м/с | 14 |
| `DashMinRange` | 4 м | 4 |
| `DashMaxRange` | 9 м | 9 |
| `DashDamage` | 30 | 30 |
| `DashRecovery` | 1,2 с | 1,2 |
| `DashCooldown` | 5 с | 5 |

Остальные числа элиты — в [[EliteWarrior]], раздел «Числа», и в таблице экземпляров [[EnemyDef]]. Числа черновые, баланс — шаг 11.

Связи: [[DashState]], [[Рывок врага]].
