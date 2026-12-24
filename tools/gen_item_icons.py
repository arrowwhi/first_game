#!/usr/bin/env python3
"""Иконки предметов: белый рисунок на прозрачном фоне из иконок game-icons.net.

У каждой иконки набора (assets/third_party/game_icons/<автор>/<имя>.svg, CC BY 3.0) ровно два контура:
чёрный квадрат фона во весь viewBox и белый рисунок. Скрипт выбрасывает фон и пишет только рисунок,
чтобы иконка лежала прямо на фоне ячейки и её можно было подкрасить через modulate. Других правок нет.

Форма исходника проверяется строго: корень svg с viewBox="0 0 512 512", ровно два path, первый — фон
«M0 0h512v512H0z» без заливки, второй — fill="#fff", в d только команды и числа. Любое отличие — ошибка
с кодом выхода 1, а не молчаливый пропуск: новая версия набора с другой разметкой должна быть замечена.

Имя результата — имя исходника в snake_case (battle-axe.svg → battle_axe.svg), без папки автора: файлы
под res:// пишутся в snake_case (CLAUDE.md, «Имена», правило 1). Два исходника с одним именем — ошибка.

Только стандартная библиотека Python 3. Результат детерминирован: повторный запуск даёт те же байты.

Запуск из корня репозитория:
    python3 -I tools/gen_item_icons.py              # записать в assets/own/ui/item_icons/
    python3 -I tools/gen_item_icons.py --check      # сравнить с файлами в папке, ничего не писать
    python3 -I tools/gen_item_icons.py --src DIR --out DIR

После записи новых файлов: godot-mono --headless --path . --import, затем в новых .import
поставить параметры остальных иконок (svg/scale, мипмапы; см. docs/Механизмы/Иконки предметов.md).
"""

import argparse
import os
import re
import sys
import xml.etree.ElementTree as ET

SVG_NS = "http://www.w3.org/2000/svg"
VIEW_BOX = "0 0 512 512"
BACKGROUND = "M0 0h512v512H0z"
# Данные контура: команды SVG, числа, пробелы и запятые. Ничего, что потребовало бы экранирования в XML.
PATH_DATA = re.compile(r"^[MmLlHhVvCcSsQqTtAaZz0-9eE.,\- ]+$")


class IconError(Exception):
    pass


def drawing_of(path):
    """Данные контура рисунка (второй path) из исходника; IconError, если форма не та."""
    try:
        root = ET.parse(path).getroot()
    except ET.ParseError as e:
        raise IconError(f"{path}: не XML: {e}")

    if root.tag != f"{{{SVG_NS}}}svg":
        raise IconError(f"{path}: корень {root.tag}, ожидался svg")
    if root.attrib != {"viewBox": VIEW_BOX}:
        raise IconError(f"{path}: атрибуты корня {root.attrib}, ожидался только viewBox=\"{VIEW_BOX}\"")
    if (root.text or "").strip():
        raise IconError(f"{path}: текст внутри svg")

    children = list(root)
    if len(children) != 2 or any(c.tag != f"{{{SVG_NS}}}path" for c in children):
        raise IconError(f"{path}: внутри svg {[c.tag for c in children]}, ожидались ровно два path")
    for c in children:
        if len(c) or (c.text or "").strip() or (c.tail or "").strip():
            raise IconError(f"{path}: у path вложенные узлы или текст")

    background, drawing = children
    if background.attrib != {"d": BACKGROUND}:
        raise IconError(f"{path}: первый path {background.attrib}, ожидался фон d=\"{BACKGROUND}\"")
    if set(drawing.attrib) != {"d", "fill"} or drawing.attrib["fill"] != "#fff":
        raise IconError(f"{path}: второй path {sorted(drawing.attrib)}, ожидались d и fill=\"#fff\"")
    data = drawing.attrib["d"]
    if not PATH_DATA.match(data):
        raise IconError(f"{path}: в d рисунка посторонние символы")
    return data


def render(data):
    return (f'<svg xmlns="{SVG_NS}" viewBox="{VIEW_BOX}">'
            f'<path fill="#fff" d="{data}"/></svg>\n').encode("utf-8")


def sources(src):
    """Пары (имя результата, путь исходника) по всем .svg в src, в порядке имён."""
    found = {}
    for folder, dirs, files in os.walk(src):
        dirs.sort()
        for name in sorted(files):
            if not name.endswith(".svg"):
                continue
            out_name = name.replace("-", "_")
            path = os.path.join(folder, name)
            if out_name in found:
                raise IconError(f"{path}: имя {out_name} уже занято {found[out_name]}")
            found[out_name] = path
    if not found:
        raise IconError(f"{src}: ни одного .svg")
    return sorted(found.items())


def main():
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    parser = argparse.ArgumentParser(description="Иконки предметов без фона из набора game-icons.net.")
    parser.add_argument("--src", default=os.path.join(root, "assets", "third_party", "game_icons"),
                        help="папка набора: <автор>/<имя>.svg")
    parser.add_argument("--out", default=os.path.join(root, "assets", "own", "ui", "item_icons"),
                        help="папка результата")
    parser.add_argument("--check", action="store_true",
                        help="не писать, а сравнить с файлами в --out: код 1 при любом отличии")
    args = parser.parse_args()

    try:
        icons = [(name, render(drawing_of(path))) for name, path in sources(args.src)]
    except IconError as e:
        print(f"ошибка: {e}", file=sys.stderr)
        return 1

    if args.check:
        differ = 0
        for name, data in icons:
            target = os.path.join(args.out, name)
            if not os.path.isfile(target):
                print(f"{name}: нет файла", file=sys.stderr)
                differ += 1
            else:
                with open(target, "rb") as f:
                    if f.read() != data:
                        print(f"{name}: отличается", file=sys.stderr)
                        differ += 1
        expected = {name for name, _ in icons}
        for name in sorted(os.listdir(args.out)) if os.path.isdir(args.out) else []:
            if name.endswith(".svg") and name not in expected:
                print(f"{name}: лишний файл, исходника нет", file=sys.stderr)
                differ += 1
        print(f"иконок {len(icons)}, отличий {differ}")
        return 1 if differ else 0

    os.makedirs(args.out, exist_ok=True)
    for name, data in icons:
        with open(os.path.join(args.out, name), "wb") as f:
            f.write(data)
        print(f"{name}: {len(data)} байт")
    return 0


if __name__ == "__main__":
    sys.exit(main())
