---
tags: [класс, сцена, интерфейс]
---

# TalentTreeView

Дерево талантов целиком: три колонки веток и описание узла под мышью. Класс `Game.Shared.TalentTreeView` наследует `HBoxContainer`, файлы `shared/ui/talents/TalentTreeView.cs` и `talent_tree_view.tscn`. Лежит в `shared/ui/`, потому что нужен и лагерю ([[TalentsScreen]]), и HUD ([[RunTalentsScreen]]), а они друг друга не видят.

Это вид: модель только читает, через [[ITalentState]]. Поэтому лагерь отдаёт ему [[TalentLoadout]], заход — [[RunTalents]].

| Член | Что делает |
|---|---|
| `Setup(TalentTreeDef?)` | дерево класса: названия и описания ([[TalentTreeDef]]); сбрасывает колонки и описание |
| `Display(ITalentState?, changing)` | нарисовать состояние; `changing` — снова поставить колонку выбора стихии |
| `ShowHint()` | вместо описания узла — общая подсказка |
| сигнал `NodePressed(id)` | щелчок по узлу, в том числе недоступному |
| сигнал `BranchPressed(id)` | щелчок по стихии |

Наведение вид обрабатывает сам. К моменту сигнала описание уже показывает нажатый узел, поэтому причину отказа экран не пишет.

## Из чего состоит

- `TalentBranchPanel` — колонка ветки: заголовок «Кровь: 5 из 10», узлы и линии между ними.
- `TalentNodeButton` — узел. Ранг «2 / 3 · цена 1»; с временными рангами — «1+1 / 3 · цена 1», постоянные плюс временные. В описании тогда «Ранг 2 из 3 (временных 1)».
- `TalentChoicePanel` — колонка выбора стихии, пока она не выбрана или меняется.
- `talent_effects_note.tscn` — жёлтая пометка «таланты пока не действуют в бою», без скрипта; стоит в обоих экранах отдельно от дерева. Видна, пока в дереве есть узлы без эффекта (`TalentTreeDef.HasNodesWithoutEffect`).

Все в той же папке. Тексты — в сцене; экран меняет их у своего экземпляра (в заходе — `_chooseText` и `_emptyDetailsText`). Нужна тема `ui_theme.tres` у предка.

## Для проверок скриптом

`ColumnIds` (Id колонок, у выбора — пустая строка), `BranchTitle(ветка)`, `NodeButton(узел)` (`Look`, `NameText`, `RankText`), `ChoicePanel` (`BranchIds`, `BranchButton`, `MessageText`), `DetailsText`, `DetailsStatus`.

## Связи

- [[Дерево талантов]], [[TalentsScreen]], [[RunTalentsScreen]], [[Общие виджеты интерфейса]].
