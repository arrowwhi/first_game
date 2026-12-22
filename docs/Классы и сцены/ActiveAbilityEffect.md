---
tags: [класс]
---

# ActiveAbilityEffect

Эффект применяемой способности (слоты Q и E). Абстрактный класс `Game.Abilities.ActiveAbilityEffect : AbilityEffect`, файл `features/abilities/ActiveAbilityEffect.cs`. Схема: [[Схема способностей]].

| Член | Что делает |
|---|---|
| `ActiveUpgrades Upgrades` | «мешок множителей» числовых усилений этой применяемой ([[ActiveUpgrades]]); пишут эффекты усилений |
| `float ManaCost` | цена в мане с усилениями: `BaseManaCost × множитель ManaCost`, округлённая вверх до целого (21,25 → 22; ошибка float до 0,001 не в счёт). Одно число и для проверки маны, и для HUD |
| `float Cooldown` | перезарядка с усилениями, с: `BaseCooldown × множитель Cooldown` |
| `protected abstract float BaseManaCost`, `BaseCooldown` | числа из ресурса наследника, без усилений |
| `float Factor(ActiveParam)` | множитель параметра от взятых усилений; 1 — усилений нет |
| `protected float Scaled(ActiveParam, float baseValue)` | итог параметра: база × множитель. Наследник так читает урон, радиус, силу лечения, длительность |
| `virtual bool CanActivate()` | можно ли применить по причинам самой способности (нет сцены удара, здоровье полное). `false` — мана не тратится, перезарядка не идёт. По умолчанию `true` |
| `abstract void Activate()` | применить. Мана уже потрачена, перезарядка уже идёт |

Общие проверки (заход идёт, герой жив, слот не на перезарядке, маны хватает), трату маны и перезарядку ведёт [[RunAbilitiesController]] в `TryUseSlot`. Цена и перезарядка читаются у эффекта, а не у ресурса: поэтому контроллер тратит и ставит итоговые числа, а HUD ([[AbilitySlotsBar]]) показывает итоговую цену ([[Усиления применяемых]]).

Применяемая способность обязана создавать такой эффект: иначе контроллер при взятии пишет ошибку, и слот не применяется.

Наследники: [[FireballEffect]], [[WhirlwindEffect]], [[HealEffect]], [[IceWaveEffect]]. Базовый: [[AbilityEffect]].
