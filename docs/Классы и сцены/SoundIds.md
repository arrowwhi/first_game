---
tags: [класс, звук]
---

# SoundIds

Константы Id звуков и музыки (шаг 12). Статический класс `Game.Shared.SoundIds`, файл `shared/SoundIds.cs`, поля типа `StringName`. В коде Id звука пишется только константой, строк нет — как действия ввода ([[InputActions]]).

Каждой константе соответствует [[SoundDef]] с тем же `Id` в наборе `data/audio/sound_bank.tres` ([[SoundBankDef]]). Константа без записи в наборе даёт одно предупреждение [[Sound]] и тишину.

| Группа | Константы (Id) |
|---|---|
| Бой | `Hit` (`hit`), `HitCritical` (`hit_critical`), `ArrowHit` (`arrow_hit`), `MagicHit` (`magic_hit`), `BowShot` (`bow_shot`), `MagicCast` (`magic_cast`), `ShieldBlock` (`shield_block`), `ShieldBreak` (`shield_break`) |
| Герой и враги | `HeroHurt` (`hero_hurt`), `HeroDeath` (`hero_death`), `HeroRevive` (`hero_revive`), `EnemyDeath` (`enemy_death`), `EnemyDash` (`enemy_dash`), `AbilityCast` (`ability_cast`) |
| Добыча | `Coin` (`coin`), `Potion` (`potion`), `Buff` (`buff`), `ItemPickup` (`item_pickup`) |
| Ход захода | `WaveStart` (`wave_start`), `WaveCleared` (`wave_cleared`), `Victory` (`victory`), `Defeat` (`defeat`), `AbilityChosen` (`ability_chosen`), `LevelUp` (`level_up`) |
| Комнаты (шаг 14) | `DoorsOpen` (`doors_open`), `DoorsClose` (`doors_close`), `RoomTransition` (`room_transition`) |
| Интерфейс и лагерь | `UiClick` (`ui_click`), `UiHover` (`ui_hover`), `ShopBuy` (`shop_buy`), `ShopSell` (`shop_sell`), `ItemMove` (`item_move`) |
| Музыка | `MusicMenu` (`music_menu`), `MusicBattle` (`music_battle`), `MusicBoss` (`music_boss`) |

Когда какой звучит — [[Звук#Список событий]].

## Связи

- Механизм: [[Звук]]. Набор: [[SoundBankDef]], [[SoundDef]]. Проигрывает: [[Sound]].
