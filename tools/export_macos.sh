#!/usr/bin/env bash
# Собирает игру для macOS (Apple Silicon) и упаковывает её в zip для отправки другу.
#
#   tools/export_macos.sh              # сборка, проверка, zip
#   tools/export_macos.sh --check-only # только проверка уже собранного приложения, без сборки
#
# Результат: build/First Game/ (приложение, «Прочитай меня.txt» и «Лицензии.txt») и build/FirstGame-macos-arm64.zip.
# Нужны godot-mono, .NET SDK и шаблоны экспорта Godot той же версии, что и редактор.
# При первой сборке dotnet скачивает с nuget.org среду .NET для osx-arm64 (около 37 МБ), дальше берёт её из ~/.nuget.
# Подробности: docs/Архитектура/Сборка приложения.md.

set -euo pipefail

PRESET="macOS"
APP_NAME="First Game"
OUT_DIR="build/${APP_NAME}"
APP_PATH="${OUT_DIR}/${APP_NAME}.app"
README_SRC="tools/macos_readme.txt"
README_NAME="Прочитай меня.txt"
LICENSES_SRC="tools/macos_licenses.txt"
LICENSES_NAME="Лицензии.txt"
ZIP_PATH="build/FirstGame-macos-arm64.zip"
GODOT_VERSION="4.8.stable.mono"
TEMPLATES_DIR="${HOME}/Library/Application Support/Godot/export_templates/${GODOT_VERSION}"

# Корень репозитория — папка над tools/, где бы ни запускали скрипт.
cd "$(dirname "$0")/.."

fail() {
    echo "Ошибка: $*" >&2
    exit 1
}

check_only=false
case "${1:-}" in
    "") ;;
    --check-only) check_only=true ;;
    *) fail "неизвестный ключ «$1». Допустимо: --check-only" ;;
esac

# Проверка собранного приложения: подпись, архитектура, среда .NET внутри.
check_app() {
    [[ -d "$APP_PATH" ]] || fail "нет приложения «$APP_PATH». Сначала соберите его: tools/export_macos.sh"

    local binary="${APP_PATH}/Contents/MacOS/${APP_NAME}"
    [[ -x "$binary" ]] || fail "в приложении нет исполняемого файла «$binary»"

    codesign --verify --deep --strict "$APP_PATH" || fail "подпись приложения не проходит проверку"
    codesign -dv "$APP_PATH" 2>&1 | grep -E "^(Identifier|Signature|CodeDirectory)" || true

    local archs
    archs="$(lipo -archs "$binary")"
    [[ "$archs" == "arm64" ]] || fail "ожидалась архитектура arm64, а в файле: $archs"

    # Godot кладёт сборку C# и среду .NET в Contents/Resources/data_<сборка>_macos_<архитектура>/.
    local data_dir
    data_dir="$(find "${APP_PATH}/Contents/Resources" -maxdepth 1 -type d -name 'data_*' | head -n 1)"
    [[ -n "$data_dir" ]] || fail "в Contents/Resources нет папки data_* со сборками C#"
    local f
    for f in Game.dll GodotSharp.dll libhostfxr.dylib libcoreclr.dylib System.Private.CoreLib.dll; do
        [[ -n "$(find "$data_dir" -name "$f" -print -quit)" ]] || fail "в $data_dir нет $f: среда .NET или сборка игры не попали в приложение"
    done

    echo "Приложение в порядке: $APP_PATH"
    echo "  архитектура: $archs"
    echo "  сборки C# и среда .NET: $data_dir"
    echo "  размер: $(du -sh "$APP_PATH" | cut -f1)"
}

if $check_only; then
    check_app
    exit 0
fi

command -v godot-mono >/dev/null || fail "не найден godot-mono"
command -v dotnet >/dev/null || fail "не найден dotnet"
[[ -f "${TEMPLATES_DIR}/macos.zip" ]] || fail "нет шаблонов экспорта: ${TEMPLATES_DIR}/macos.zip. Установите их в редакторе: Editor → Manage Export Templates"
[[ -f "$README_SRC" ]] || fail "нет файла $README_SRC"
[[ -f "$LICENSES_SRC" ]] || fail "нет файла $LICENSES_SRC"

# Godot из терминала C# не собирает: редактор, который ведёт экспорт, грузит сборку из .godot/mono/temp/bin/Debug.
# Сначала сборка, потом импорт ресурсов. Саму сборку для приложения (dotnet publish -c ExportRelease
# -r osx-arm64 со средой .NET внутри) Godot делает во время экспорта.
echo "== Сборка C#"
dotnet build Game.csproj
echo "== Импорт ресурсов"
godot-mono --headless --path . --import

echo "== Экспорт"
rm -rf "$OUT_DIR" "$ZIP_PATH"
mkdir -p "$OUT_DIR"
# build/ лежит внутри res://: без .gdignore Godot сканирует прошлые сборки, и их файлы (*.json из data_*)
# могут попасть в pck. В пресете build/* тоже исключён.
touch build/.gdignore
godot-mono --headless --path . --export-release "$PRESET" "$APP_PATH"

echo "== Проверка"
check_app

echo "== Упаковка"
cp "$README_SRC" "${OUT_DIR}/${README_NAME}"
# Godot и .NET распространяются по MIT: текст лицензии едет вместе с игрой.
cp "$LICENSES_SRC" "${OUT_DIR}/${LICENSES_NAME}"
# ditto сохраняет права, ссылки и подпись внутри .app; --keepParent кладёт в архив саму папку «First Game».
ditto -c -k --keepParent "$OUT_DIR" "$ZIP_PATH"

echo
echo "Готово: $(pwd)/$ZIP_PATH ($(du -h "$ZIP_PATH" | cut -f1))"
