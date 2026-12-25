namespace Game.Core.Talents;

/// <summary>
/// Узел дерева талантов как данные (DESIGN.md, 6.7): ярус, сколько у него рангов, сколько очков стоит ранг и числа
/// по рангам. Что узел делает в бою, здесь не записано: эффекты появятся отдельно и возьмут числа через <see cref="ValueAt"/>.
/// Ресурс <c>TalentNodeDef</c> отдаёт эту запись через <c>ToSpec()</c>, имя и описание остаются там.
/// </summary>
// Класс, а не record: внутри словарь, и сравнение record по значению сравнило бы его по ссылке.
public sealed class TalentNodeSpec
{
    /// <summary>Ярус корня ветки.</summary>
    public const int RootTier = 1;

    /// <summary>Ярус двух средних узлов ветки.</summary>
    public const int MiddleTier = 2;

    /// <summary>Ярус ключевого узла ветки.</summary>
    public const int KeystoneTier = 3;

    /// <summary>Больше рангов у узла не бывает.</summary>
    public const int MaxRanks = 3;

    /// <summary>Дороже ранг не бывает.</summary>
    public const int MaxRankCost = 3;

    private readonly Dictionary<string, float[]> _values = new(StringComparer.Ordinal);

    /// <param name="id">Id узла: по нему раскладку пишет сохранение, поэтому после выпуска он не меняется. Не пустой.</param>
    /// <param name="tier">Ярус: 1 — корень, 2 — средний, 3 — ключевой.</param>
    /// <param name="ranks">Число рангов, 1–<see cref="MaxRanks"/>.</param>
    /// <param name="rankCost">Цена одного ранга в очках, 1–<see cref="MaxRankCost"/>.</param>
    /// <param name="values">
    /// Числа узла по имени («heal» → 0,02; 0,04; 0,06). У каждого либо по значению на ранг, либо одно на все ранги.
    /// <c>null</c> — чисел нет.
    /// </param>
    /// <exception cref="ArgumentNullException">Id или список значений равен <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Ярус, число рангов или цена вне допустимого, значение не конечное.</exception>
    /// <exception cref="ArgumentException">Пустой Id или имя числа, значений не одно и не по числу рангов.</exception>
    public TalentNodeSpec(string id, int tier, int ranks, int rankCost, IReadOnlyDictionary<string, float[]>? values = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        RequireInRange(tier, RootTier, KeystoneTier, nameof(tier), $"Ярус узла {id}");
        RequireInRange(ranks, 1, MaxRanks, nameof(ranks), $"Число рангов узла {id}");
        RequireInRange(rankCost, 1, MaxRankCost, nameof(rankCost), $"Цена ранга узла {id}");

        foreach ((string key, float[] byRank) in values ?? new Dictionary<string, float[]>())
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException($"У узла {id} число без имени.", nameof(values));
            if (byRank is null)
                throw new ArgumentNullException(nameof(values), $"Узел {id}, число {key}: значений нет.");
            if (byRank.Length != 1 && byRank.Length != ranks)
                throw new ArgumentException(
                    $"Узел {id}, число {key}: значений {byRank.Length}, а нужно одно или по числу рангов ({ranks}).", nameof(values));
            foreach (float value in byRank)
            {
                if (!float.IsFinite(value))
                    throw new ArgumentOutOfRangeException(nameof(values), value, $"Узел {id}, число {key}: значение должно быть конечным.");
            }

            // Своя копия массива: запись не меняется, даже если вызывающий потом поправит свой.
            _values.Add(key, byRank.ToArray());
        }

        Id = id;
        Tier = tier;
        Ranks = ranks;
        RankCost = rankCost;
    }

    public string Id { get; }

    /// <summary>Ярус: <see cref="RootTier"/>, <see cref="MiddleTier"/> или <see cref="KeystoneTier"/>.</summary>
    public int Tier { get; }

    /// <summary>Сколько рангов можно взять.</summary>
    public int Ranks { get; }

    /// <summary>Цена одного ранга в очках.</summary>
    public int RankCost { get; }

    /// <summary>Сколько очков стоит узел целиком.</summary>
    public int TotalCost => Ranks * RankCost;

    /// <summary>Имена чисел узла.</summary>
    public IReadOnlyCollection<string> ValueNames => _values.Keys;

    /// <summary>Есть ли у узла число с таким именем.</summary>
    public bool HasValue(string name) => _values.ContainsKey(name);

    /// <summary>Значение числа на ранге. Число, заданное один раз, одинаково на всех рангах.</summary>
    /// <exception cref="ArgumentException">Числа с таким именем нет.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Ранг вне 1–<see cref="Ranks"/>.</exception>
    public float ValueAt(string name, int rank)
    {
        RequireInRange(rank, 1, Ranks, nameof(rank), $"Ранг узла {Id}");
        float[] byRank = Find(name);
        return byRank.Length == 1 ? byRank[0] : byRank[rank - 1];
    }

    /// <summary>Значения числа как в данных: одно на все ранги или по одному на ранг. Для описания узла.</summary>
    /// <exception cref="ArgumentException">Числа с таким именем нет.</exception>
    public IReadOnlyList<float> Values(string name) => Find(name).AsReadOnly();

    private float[] Find(string name) =>
        _values.TryGetValue(name, out float[]? byRank)
            ? byRank
            : throw new ArgumentException($"У узла {Id} нет числа «{name}».", nameof(name));

    private static void RequireInRange(int value, int min, int max, string parameter, string what)
    {
        if (value < min || value > max)
            throw new ArgumentOutOfRangeException(parameter, value, $"{what}: нужно от {min} до {max}.");
    }
}
