---
tags: [модель]
---

# Wallet

Золото героя. Класс `Game.Core.Progression.Wallet`, файл `core/Progression/Wallet.cs`.

```csharp
public sealed class Wallet
{
    public Wallet(int amount = 0);

    public int Amount { get; }

    public bool CanAfford(int cost);
    public void Add(int amount);
    public bool TrySpend(int cost);

    public event Action<int>? Changed;
}
```

- **Одна валюта**, `int`, не меньше нуля (`DESIGN.md`, раздел 9). Конструктор с числом — восстановление из сохранения.
- `TrySpend` — **отказ** (`false`, ничего не меняется), если золота меньше цены.
- `Add` при переполнении `int` бросает `OverflowException`, количество не меняется (`checked`).
- Отрицательные суммы — `ArgumentOutOfRangeException`.
- `Changed(новое количество)` приходит после изменения. Сумма 0 события не даёт.

Кто пользуется: [[Shop]]. Как работает: [[Магазин и цены]].

## Тесты

`tests/Progression/WalletTests.cs`.
