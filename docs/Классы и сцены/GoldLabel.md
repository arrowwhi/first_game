---
tags: [класс, сцена, интерфейс]
---

# GoldLabel

Строка золота: монета и сумма с разделением разрядов («1 250»). Класс `Game.Shared.GoldLabel` наследует `HBoxContainer`, файлы `shared/ui/GoldLabel.cs` и `shared/ui/gold_label.tscn`.

| Член | Смысл |
|---|---|
| `Amount` (`[Export]`, `int`) | сколько показать; экран задаёт по событию `Wallet.Changed` ([[Wallet]]) |
| `Short` (`[Export]`, `bool`) | не хватает на покупку: сумма цветом «хуже» вместо цвета золота |
| `Text` | текст суммы, как на экране; до готовности узла — та же запись из `Amount`; для проверок скриптом |

Монета — `Panel` 16 × 16 с круглой рамкой, окрашенная цветом золота темы (`ItemColors/gold`, [[Общие виджеты интерфейса]]). Сумму записывает `ItemTextFormat.Gold` ([[ItemTextFormat]]).

Образец — [[UiGalleryTest]].
