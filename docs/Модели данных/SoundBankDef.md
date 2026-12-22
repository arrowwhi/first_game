---
tags: [модель, ресурс, звук]
---

# SoundBankDef

Набор звуков игры (шаг 12): какие файлы звучат на какие события, с какой громкостью и пределами. Класс ресурса `Game.Shared.SoundBankDef : Resource`, файл `shared/audio/SoundBankDef.cs`, помечен `[GlobalClass]`. Экземпляр — `data/audio/sound_bank.tres`, его читает автозагрузка [[Sound]] (поле `_bank` в `app/sound.tscn`). Записи для Core нет: звук — дело слоя Godot.

Класс лежит в `shared/`, а не в фиче: им пользуются автозагрузка (`app/`) и константы [[SoundIds]], а фичи звука нет.

## Поля

| Поле | Смысл |
|---|---|
| `Id` | имя файла без `.tres` (`sound_bank`) |
| `Sounds` | звуки событий, подресурсы [[SoundDef]]; Id не повторяются |
| `Music` | фоновые треки, подресурсы [[SoundDef]] |

Явный список, а не сканирование папки (`CLAUDE.md`, «Данные», правило 5). Заменить звук — подменить файл в `Streams` нужной записи, код не меняется.

## Экземпляр `sound_bank.tres`

33 звука и 3 трека, файлы из `assets/own/audio/`. Числа черновые; громкость в дБ, интервал в секундах.

| Id | `VolumeDb` | `PitchJitter` | `MaxPolyphony` | `MinInterval` |
|---|---|---|---|---|
| `hit` | −6 | 0,08 | 4 | 0,04 |
| `hit_critical` | −3 | 0,05 | 3 | 0,05 |
| `arrow_hit` | −7 | 0,08 | 4 | 0,04 |
| `magic_hit` | −8 | 0,06 | 4 | 0,04 |
| `bow_shot`, `magic_cast` | −6, −7 | 0,05 | 3 | 0,05 |
| `shield_block` | −4 | 0,05 | 3 | 0,05 |
| `shield_break` | −1 | 0 | 1 | 0,3 |
| `dodge_roll` | −6 | 0,06 | 2 | 0,1 |
| `barrier_raise` | −4 | 0 | 1 | 0,2 |
| `barrier_hit` | −6 | 0,06 | 3 | 0,05 |
| `barrier_break` | −2 | 0 | 1 | 0,3 |
| `hero_hurt` | −4 | 0,06 | 2 | 0,12 |
| `hero_death`, `hero_revive` | 0, −2 | 0 | 1 | 0,5 |
| `enemy_death` | −6 | 0,1 | 4 | 0,05 |
| `enemy_dash` | −6 | 0,05 | 2 | 0,1 |
| `ability_cast` | −4 | 0,03 | 2 | 0,1 |
| `coin` | −8 | 0,06 | 3 | 0,04 |
| `potion`, `buff`, `item_pickup` | −5, −4, −4 | 0,04, 0, 0 | 2 | 0,1 |
| `level_up` | 0 | 0 | 1 | 0,3 |
| `ability_chosen` | −3 | 0 | 1 | 0,1 |
| `wave_start`, `wave_cleared` | −1, −2 | 0 | 1 | 0,3 |
| `victory`, `defeat` | 0 | 0 | 1 | 0,5 |
| `ui_click` | −8 | 0,03 | 3 | 0,03 |
| `ui_hover` | −16 | 0,03 | 2 | 0,05 |
| `shop_buy`, `shop_sell` | −4 | 0 | 2 | 0,05 |
| `item_move` | −6 | 0,05 | 2 | 0,05 |
| музыка `music_menu`, `music_battle`, `music_boss` | −10, −10, −9 | — | — | — |

Файл правится руками или в инспекторе редактора; сценарий `tools/gen_audio.py` пишет только звуки, набор он не трогает ([[Звук#Файлы]]).

## Связи

- Запись набора: [[SoundDef]]. Константы Id: [[SoundIds]].
- Читает: [[Sound]]. Механизм: [[Звук]].
