# Сторонние ассеты

Паки KayKit распространяются под лицензией CC0 (общественное достояние): указывать автора не обязательно, но мы ведём этот список, чтобы знать происхождение каждого файла. Значки предметов game-icons.net — под лицензией CC BY 3.0: авторов и пометку об изменениях обязательно указывать и в игре, это сделано в `tools/macos_licenses.txt` (файл `Лицензии.txt` рядом с приложением). Текст лицензии или условия набора лежат в папке каждого пака (`LICENSE.txt`, у значков `license.txt`).

| Папка | Пак | Автор | Источник | Версия источника | Дата загрузки | Лицензия |
|---|---|---|---|---|---|---|
| `kaykit_adventurers/` | KayKit: Adventurers Character Pack 1.0 | Kay Lousberg, www.kaylousberg.com | https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0 | коммит `672074b` от 2023-09-16 | 2026-12-21; `Rogue.glb`, `Mage.glb` — 2026-12-24 | CC0 |
| `kaykit_skeletons/` | KayKit: Skeletons Character Pack 1.0 | Kay Lousberg, www.kaylousberg.com | https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Skeletons-1.0 | коммит `15b62b9` от 2024-02-02 | 2026-12-21 | CC0 |
| `kaykit_dungeon/` | KayKit: Dungeon Remastered 1.0 | Kay Lousberg, www.kaylousberg.com | https://github.com/KayKit-Game-Assets/KayKit-Dungeon-Remastered-1.0 | коммит `b0ca9bd` от 2023-09-29 | 2026-12-21 | CC0 |
| `game_icons/` | game-icons.net: значки предметов | Lorc (http://lorcblog.blogspot.com), Delapouite (http://delapouite.com), Carl Olsen (https://twitter.com/unstoppableCarl), Willdabeast (http://wjbstories.blogspot.com) | https://game-icons.net, https://github.com/game-icons/icons | коммит `82d948812bfe3f269ef8f731dcdb07b08160edc4` | 2026-12-24 | CC BY 3.0 |

## Что взято

- **kaykit_adventurers**: из персонажей `Knight.glb` (воин; 76 анимаций, щиты и мечи), `Rogue.glb` (лучник; ножи, арбалеты, метательное) и `Mage.glb` (маг; книги, палочка, посох). Все три с того же коммита `672074b`; `Rogue.glb` и `Mage.glb` загружены 2026-12-24. Скелет и 76 анимаций у трёх моделей одинаковые, текстуры встроены и вынуты Godot при импорте (`Knight_knight_texture.png`, `Rogue_rogue_texture.png`, `Mage_mage_texture.png`). Остальные персонажи пака (Barbarian, Rogue_Hooded) не скопированы. Из папки оружия и предметов взято всё в формате glTF.
- **kaykit_skeletons**: все четыре скелета (`Skeleton_Minion`, `Skeleton_Warrior`, `Skeleton_Rogue`, `Skeleton_Mage`) и всё их оружие в формате glTF.
- **kaykit_dungeon**: все 203 модели в формате GLB.

- **game_icons**: 17 значков в формате SVG, по одному на каждую базу предмета и каждый именной предмет, плюс `license.txt` набора. Lorc: `broadsword`, `battle-axe`, `pocket-bow`, `wizard-staff`, `visored-helm`, `leather-boot`, `gem-pendant`, `shining-sword`, `lightning-bow`, `bordered-shield`, `boots`. Delapouite: `crescent-staff`, `skull-staff`, `emerald-necklace`. Carl Olsen: `crossbow`. Willdabeast: `round-shield`, `chain-mail`. Исходники в папке не правятся и в игру не попадают (в папке `.gdignore`). **Изменено:** в игре используются производные файлы `assets/own/ui/item_icons/*.svg`, у которых убран чёрный квадрат фона, а рисунок оставлен как есть. Делает их скрипт `tools/gen_item_icons.py`.

Форматы FBX и OBJ, образцы картинок и отдельные текстуры (они уже встроены в GLB) не копировались. Файлы лежат с исходными именами и не правятся.
