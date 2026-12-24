# Сторонние ассеты

Все паки распространяются под лицензией CC0 (общественное достояние). Указывать автора не обязательно, но мы ведём этот список, чтобы знать происхождение каждого файла. Текст лицензии лежит в папке каждого пака (`LICENSE.txt`).

| Папка | Пак | Автор | Источник | Версия источника | Дата загрузки | Лицензия |
|---|---|---|---|---|---|---|
| `kaykit_adventurers/` | KayKit: Adventurers Character Pack 1.0 | Kay Lousberg, www.kaylousberg.com | https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Adventures-1.0 | коммит `672074b` от 2023-09-16 | 2026-12-21; `Rogue.glb`, `Mage.glb` — 2026-12-24 | CC0 |
| `kaykit_skeletons/` | KayKit: Skeletons Character Pack 1.0 | Kay Lousberg, www.kaylousberg.com | https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Skeletons-1.0 | коммит `15b62b9` от 2024-02-02 | 2026-12-21 | CC0 |
| `kaykit_dungeon/` | KayKit: Dungeon Remastered 1.0 | Kay Lousberg, www.kaylousberg.com | https://github.com/KayKit-Game-Assets/KayKit-Dungeon-Remastered-1.0 | коммит `b0ca9bd` от 2023-09-29 | 2026-12-21 | CC0 |

## Что взято

- **kaykit_adventurers**: из персонажей `Knight.glb` (воин; 76 анимаций, щиты и мечи), `Rogue.glb` (лучник; ножи, арбалеты, метательное) и `Mage.glb` (маг; книги, палочка, посох). Все три с того же коммита `672074b`; `Rogue.glb` и `Mage.glb` загружены 2026-12-24. Скелет и 76 анимаций у трёх моделей одинаковые, текстуры встроены и вынуты Godot при импорте (`Knight_knight_texture.png`, `Rogue_rogue_texture.png`, `Mage_mage_texture.png`). Остальные персонажи пака (Barbarian, Rogue_Hooded) не скопированы. Из папки оружия и предметов взято всё в формате glTF.
- **kaykit_skeletons**: все четыре скелета (`Skeleton_Minion`, `Skeleton_Warrior`, `Skeleton_Rogue`, `Skeleton_Mage`) и всё их оружие в формате glTF.
- **kaykit_dungeon**: все 203 модели в формате GLB.

Форматы FBX и OBJ, образцы картинок и отдельные текстуры (они уже встроены в GLB) не копировались. Файлы лежат с исходными именами и не правятся.
