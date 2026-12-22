---
tags: [модель, ресурс]
---

# BarrierMoveDef

Числа барьера мага ([[Барьер]]). Наследник [[HeroMoveDef]], файл `shared/moves/BarrierMoveDef.cs`, экземпляр `data/moves/barrier.tres` («Барьер»).

| Поле | `barrier.tres` | Смысл |
|---|---|---|
| `Duration` | 2 | сколько секунд держится поднятый барьер |
| `ManaCost` | 15 | цена поднятия в мане |
| `Cooldown` | 6 | перезарядка, с, от поднятия |

Предела поглощения здесь нет: это характеристика `BarrierCapacity` героя (30 + 2 × Интеллект в `hero_stat_rules.tres`, [[StatId]]), её читает [[Barrier]] при поднятии. Поэтому `UsedStats` ([[HeroMoveDef]]) возвращает `[BarrierCapacity]`: строку «Прочность барьера» в лагере видит только класс с этим приёмом ([[ClassStatRelevance]]). `ToSpec()` → [[BarrierRules]].
