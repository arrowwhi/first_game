---
tags: [класс, сцена, интерфейс]
---

# HitFeedback

Презентер отклика на попадание (шаг 12): цифры урона и лечения над целями, вспышки частиц в точке удара, тряска камеры. Класс `Game.Hud.HitFeedback` наследует `Node3D`, файлы `features/hud/hit_feedback/HitFeedback.cs` и `features/hud/hit_feedback/hit_feedback.tscn`. Как всё работает и почему так — [[Отклик на попадание]].

По правилам интерфейса (MVP) это презентер: модели — компоненты целей ([[HurtboxComponent]], [[HealthComponent]]), [[Shield]] героя, тело босса ([[Enemy]]); вид — надписи [[DamageNumber]] и сцены вспышек. Модели он только читает. Камеру трясёт вызовом `FollowCamera.AddShake`.

## Где стоит

Экземпляр `hit_feedback.tscn` — последний ребёнок [[HudRoot]] с уникальным именем `%HitFeedback`. Хотя HUD — `CanvasLayer`, узел трёхмерный: его дети (надписи и вспышки) рисуются в мире окна, а сам узел стоит в начале координат. `process_mode = Pausable` (у HUD — `Always`): на паузе надписи и частицы стоят вместе с миром.

## Настройки (`[Export]`)

| Поле | В сцене / по умолчанию | Смысл |
|---|---|---|
| `_numberScene` | `damage_number.tscn` | сцена надписи |
| `_hitEffect`, `_critEffect`, `_blockEffect` | `assets/own/vfx/hit_spark.tscn`, `crit_spark.tscn`, `block_spark.tscn` | вспышки; пустое поле — без вспышки |
| `_maxNumbers` | 40 | надписей одновременно; сверх — переиспользуется самая старая |
| `_maxEffects` | 24 | вспышек одновременно, вместе с ждущими удаления в конце кадра; сверх предела новая вспышка не создаётся |
| `_enemyHitColor`, `_critColor`, `_heroHitColor`, `_healColor`, `_blockColor` | см. [[Отклик на попадание]] | цвета надписей |
| `_fontSize`, `_critFontSize` | 40, 64 | размер шрифта |
| `_blockText`, `_barrierText`, `_critSuffix` | «Блок», «Барьер», «!» (первые два записаны и в `hit_feedback.tscn`) | тексты; «Барьер» — когда удар поглотил барьер мага (перехватчик зоны цели — [[Barrier]]), «Блок» — щит |
| `_numberHeight`, `_numberSpread` | 2,5 м, 0,35 м | где появляется надпись |
| `_numberAboveEnemyTop` | 0,9 м | у врага надпись не ниже верха его тела (`Enemy.BodyTopHeight`) плюс это: над полоской здоровья ([[EnemyHealthBars]]); разброс по глубине у врага — только от камеры |
| `_effectHeight`, `_effectTowardSource` | 1,2 м, 0,4 м | где вспышка |
| `_shakeHeroHit`, `_shakeShieldBreak`, `_shakeBossArea`, `_shakeBossDeath` | 0,3, 0,5, 0,45, 0,8 | сила тряски |

Числа черновые.

## Открытое

| Член | Что делает |
|---|---|
| `SetupHero(Hero hero)` | подписка на героя: красные цифры, «Блок» или «Барьер», зелёное лечение, тряска при уроне и пробитии щита. Зовёт [[HudRoot]] вместе со слотами оружия |
| `TrackEnemy(Enemy enemy)` | подписка на врага; у босса ещё тряска при смерти и при каждом его круге. Повторный вызов ничего не делает. Зовёт [[HudRoot]] по `EnemySpawned` |
| `TrackTarget(Node3D owner)` | любая цель с дочерними `HurtboxComponent` и `HealthComponent` (мишень [[HitFeedbackTest]]) |
| `DamageNumbersEnabled`, `HitEffectsEnabled` | переключатели цифр и вспышек (`[Export]`, по умолчанию `true`); выключение убирает видимые |
| `LiveNumberCount`, `LiveEffectCount`, `TrackedCount` | для проверок: живые надписи, вспышки, цели с подпиской |

## Подписки

На каждую цель отклик хранит запись с делегатами обработчиков (лямбды с захватом цели), чтобы потом отписаться ими же. Подписка: `HurtboxComponent.HitResolved`, `HealthComponent.Healed`, `TreeExiting` цели; у босса `Enemy.Died`. Отписка — по `TreeExiting` цели и от всех в `_ExitTree`; при повторном входе в дерево герой подключается снова, врагов заново передаст [[HudRoot]] (он при привязке захода перебирает живых).

Круги босса: каждый кадр `_Process` смотрит `AreaAttackState.LastStrike` босса; новый круг — `Connect(AreaStrike.SignalName.Struck, Callable.From(OnBossStrikeStruck))`.

## Связи

- Механизм: [[Отклик на попадание]].
- Подключает: [[HudRoot]]. Трясёт: [[FollowCamera]].
- Тестовая сцена: [[HitFeedbackTest]].
