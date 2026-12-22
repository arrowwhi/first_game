---
tags: [модель, ресурс]
---

# KnockbackDef

Числа пассивной способности оружия. Класс ресурса `Game.Abilities.KnockbackDef : AbilityDef`, файл `features/abilities/melee/KnockbackDef.cs`. Экземпляр `data/abilities/knockback.tres`. Как работает: [[Отбрасывание]]. Эффект на заход — [[KnockbackEffect]] (`CreateEffect()`).

| Поле | В `knockback.tres` | Смысл |
|---|---|---|
| `Speed` | 12 | начальная скорость отброса, м/с |
| `Duration` | 0,3 | за сколько секунд скорость линейно спадает до нуля; путь ≈ Speed × Duration / 2 ≈ 1,8 м |

`Kind` = 1, `Weapon` = 1, `MaxTakes` = 1 (меняет механику). Числа черновые.
