---
tags: [ресурс]
---

# NodeValueTalentDef

Эффект узла, который меняет число другого узла: «Длинная рука» — радиус «Кругового удара», «Ураган» — на котором взмахе он бьёт. Наследник [[TalentEffectDef]], `features/abilities/talents/common/`.

| Поле | Смысл |
|---|---|
| `TargetNode` | Id узла, чьё число меняется; у него должен быть свой `Effect` |
| `TargetValue` | имя числа в том узле |
| `Change` | 1 — доля, 2 — прибавка, 3 — замена (`TalentValueChange`, [[TalentNodeValues]]) |
| `ValueName` | имя числа этого узла: на сколько меняется |
