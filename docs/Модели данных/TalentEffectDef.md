---
tags: [ресурс]
---

# TalentEffectDef

Что узел дерева талантов делает в бою: подресурс узла `TalentNodeDef.Effect` ([[TalentNodeDef]]). Абстрактный ресурс, `shared/talents/TalentEffectDef.cs`.

| Член | Смысл |
|---|---|
| `RequiredValues` | имена чисел узла, без которых эффект не работает |

В `shared/` он знает только это: дерево показывает лагерь, а о бое `shared/` не знает. Создаёт эффект наследник из способностей — `RunTalentEffectDef.CreateEffect()` (`features/abilities/talents/`), он возвращает [[TalentEffect]].

Игровых чисел в эффекте нет, они в `Values` узла. Исключение — то, что игроку не показывается: сцена кругового удара и длительность отброса.

Наследники: общие — `StatTalentDef`, [[NodeValueTalentDef]], `LifestealTalentDef`, `KillHealTalentDef`, `HealingTalentDef`, `DamageReductionTalentDef`; воина — `OverhealShieldTalentDef`, `SecondWindTalentDef`, `LowHealthCritTalentDef`, `CircularStrikeTalentDef`, `StrikeKnockbackTalentDef`. Что какой делает — [[Эффекты талантов воина]], как добавить — [[Дерево талантов#Как добавить эффект узлу]].
