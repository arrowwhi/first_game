# Короткие команды проекта. Список с описаниями: make help
#
# Godot из терминала C# не собирает, поэтому цели запуска (run, level, rooms, scene)
# сначала собирают Game.csproj. Подробности команд — в CLAUDE.md, раздел «Команды».

GODOT  ?= godot-mono
DOTNET ?= dotnet

# .NET стоит вне стандартного PATH.
export PATH := /usr/local/share/dotnet:$(PATH)

.DEFAULT_GOAL := help

.PHONY: help build test import run level rooms scene editor smoke update \
        check check-quick check-window check-list check-one \
        export export-check clean

help: ## Показать этот список
	@awk 'BEGIN { FS = ":.*## " } /^[a-z-]+:.*## / { printf "  make %-14s %s\n", $$1, $$2 }' $(MAKEFILE_LIST)
	@echo
	@echo "  Примеры:"
	@echo "    make scene SCENE=res://features/dev_tools/moves_test.tscn"
	@echo "    make check-one NAME=camp/router_cycle"

# --- Сборка и тесты ---

build: ## Собрать игру (Game.csproj вместе с core/)
	$(DOTNET) build Game.csproj

test: ## Модульные тесты логики (движок не нужен)
	$(DOTNET) test tests/Game.Core.Tests.csproj

import: ## Переимпортировать ресурсы (после новых файлов или свежей сборки)
	$(GODOT) --headless --path . --import

# --- Запуск ---

run: build ## Собрать и запустить игру с главного меню
	$(GODOT) --path .

level: build ## Собрать и запустить сразу заход, без меню и лагеря
	$(GODOT) --path . res://app/main.tscn

rooms: build ## Собрать и запустить сразу бесконечный заход по комнатам, без меню и лагеря
	$(GODOT) --path . res://app/main_endless.tscn

scene: build ## Собрать и запустить одну сцену: make scene SCENE=res://путь.tscn
	@test -n "$(SCENE)" || { echo "Нужна сцена: make scene SCENE=res://путь/к/сцене.tscn"; exit 2; }
	$(GODOT) --path . $(SCENE)

editor: ## Открыть редактор Godot
	$(GODOT) --path . --editor

smoke: build ## Запустить без окна на 20 кадров: проверка, что игра стартует
	HOME="$$(mktemp -d)" $(GODOT) --headless --path . --quit-after 20

update: ## Подтянуть main, пересобрать и переимпортировать
	git pull --ff-only
	$(DOTNET) build Game.csproj
	$(GODOT) --headless --path . --import

# --- Проверки ---

check: ## Вся регрессия: сборка, тесты, импорт, сцены, сценарии, GC
	checks/run.sh

check-quick: ## Регрессия без долгих заходов и прогонов GC
	checks/run.sh --quick

check-window: ## Регрессия плюс сценарии в настоящем окне
	checks/run.sh --window

check-list: ## Список проверочных сценариев
	checks/run.sh --list

check-one: ## Один сценарий: make check-one NAME=папка/имя
	@test -n "$(NAME)" || { echo "Нужно имя: make check-one NAME=папка/имя (список: make check-list)"; exit 2; }
	checks/run.sh $(NAME)

# --- Сборка приложения ---

export: ## Собрать приложение для macOS (arm64) и zip в build/
	tools/export_macos.sh

export-check: ## Проверить уже собранное приложение: подпись, архитектура, .NET
	tools/export_macos.sh --check-only

clean: ## Удалить результаты сборки C# и папку build/
	$(DOTNET) clean Game.csproj
	rm -rf build
