using System;
using System.IO;
using Game.Items;
using Godot;

namespace Game.DevTools;

/// <summary>
/// Снимок чисел баланса для расчёта экономики без движка (шаг 11, проход по балансу): запись и сверка
/// <c>tests/Balance/balance_data.json</c>. Сам снимок собирает <see cref="BalanceSnapshot"/> из кеша ресурсов
/// (тот же код зовёт админка данных после записи <c>.tres</c>); здесь только запуск из сценария и сравнение текста.
/// С шага 14 в снимке и правила бесконечного режима (раздел <c>endless</c>): правка <c>endless_rules.tres</c> без
/// перезаписи снимка тоже роняет сверку.
/// <para>
/// Два режима: запись снимка и сравнение (снимок совпадает с данными или расходится, как <see cref="ItemDataCheck"/>).
/// Запуск — сценарий <c>checks/balance/export_balance_data.gd</c> (инструкция в нём). В игру не входит.
/// </para>
/// </summary>
public partial class BalanceDataProbe : RefCounted
{
    /// <summary>Путь снимка в репозитории (<see cref="BalanceSnapshot.SnapshotPath"/>).</summary>
    public const string SnapshotPath = BalanceSnapshot.SnapshotPath;

    /// <summary>
    /// Пишет снимок (<paramref name="check"/> = false) или сравнивает его с данными (true).
    /// Возвращает код выхода: 0 — записан или совпадает, 1 — расходится или ошибка.
    /// </summary>
    public int Run(bool check)
    {
        string path = ProjectSettings.GlobalizePath(SnapshotPath);
        string json;
        try
        {
            json = BuildJson();
        }
        // Неверные данные приходят исключениями из конструкторов записей Core.
        catch (Exception e)
        {
            GD.PushError($"BalanceDataProbe: данные не собрались: {e.GetType().Name}: {e.Message}");
            return 1;
        }

        if (!check)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
            GD.Print($"BalanceDataProbe: снимок записан в {path}");
            return 0;
        }

        if (!File.Exists(path))
        {
            GD.PushError($"BalanceDataProbe: снимка нет: {path}");
            return 1;
        }

        string saved = File.ReadAllText(path).Replace("\r\n", "\n");
        if (saved == json)
        {
            GD.Print("BalanceDataProbe: снимок совпадает с данными");
            return 0;
        }

        string[] a = saved.Split('\n');
        string[] b = json.Split('\n');
        int line = 0;
        while (line < a.Length && line < b.Length && a[line] == b[line])
            line++;
        // Расхождение — не ошибка движка: сценарий печатает FAIL по коду возврата, строки ERROR в журнале не нужно.
        GD.Print($"BalanceDataProbe: снимок расходится с данными, первая разница в строке {line + 1}: "
            + $"в снимке «{(line < a.Length ? a[line].Trim() : "<конец>")}», в данных «{(line < b.Length ? b[line].Trim() : "<конец>")}». "
            + "Перезапишите снимок: сценарий без ключа --check.");
        return 1;
    }

    /// <summary>Собирает JSON снимка из кеша ресурсов (<see cref="BalanceSnapshot.BuildJson"/>).</summary>
    public string BuildJson() => new BalanceSnapshot().BuildJson();
}
