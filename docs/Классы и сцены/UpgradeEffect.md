---
tags: [класс]
---

# UpgradeEffect

Общая часть эффекта усиления применяемой. Обобщённый абстрактный класс `Game.Abilities.UpgradeEffect<TActive> : AbilityEffect where TActive : ActiveAbilityEffect`, файл `features/abilities/upgrades/UpgradeEffect.cs`.

Обобщённый класс с ограничением `where` похож на шаблон C++ с `requires`: `TActive` — любой наследник [[ActiveAbilityEffect]], проверяется при компиляции.

| Член | Что делает |
|---|---|
| `TActive? Target` | эффект применяемой, пока усиление подключено |
| `OnAttached` (закрыт для наследников, `sealed`) | `Target = Context.FindEffect(Def.Upgrades) as TActive` ([[AbilityContext]]); не нашлось — ошибка в журнале, усиление не действует; иначе `OnTargetAttached(Target)` |
| `OnDetached` (`sealed`) | `OnTargetDetached(Target)`, `Target = null` |
| `OnTaken` (`sealed`) | если подключено — `OnTargetTaken(Target, times)` |
| `abstract OnTargetAttached(TActive)` / `OnTargetDetached(TActive)` | что повесить на применяемую и как снять |
| `virtual OnTargetTaken(TActive, int)` | ещё одно взятие (у механических не бывает) |

Наследники: [[ActiveUpgradeEffect]] (`TActive` = `ActiveAbilityEffect`), [[BurningGroundEffect]], [[DoubleSpinEffect]], [[ProtectiveFlashEffect]], [[FreezeEffect]]. Как работает: [[Усиления применяемых]].
