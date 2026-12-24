using System;
using System.Linq;
using Game.Core.Items;
using Godot;

namespace Game.Items;

/// <summary>
/// Именной предмет (DESIGN.md, 6.3): сделан вручную, бонусы и их значения заданы заранее. Экземпляры лежат
/// в data/items/named/, список для игры — <see cref="ItemDatabaseDef.NamedItems"/>. В Core уходит через
/// <see cref="ToSpec()"/> как <see cref="NamedItemSpec"/>. Во время игры только читается.
/// <para>
/// Уровень у именного, как у обычной добычи, равен ступени сложности: значения бонусов здесь — на уровне 1,
/// дальше они растут по формуле базы. Бонусы не обязаны входить в набор слота базы, их число не обязано
/// совпадать с редкостью. Отдельной редкости «именной» нет: цвет и подпись «Именной» интерфейс берёт по признаку
/// <see cref="ItemInstance.NamedId"/>, а цена считается по <see cref="Rarity"/>.
/// </para>
/// </summary>
[GlobalClass]
public partial class NamedItemDef : Resource
{
    /// <summary>Имя файла .tres без расширения. Его пишет сохранение: после появления сохранений не меняется.</summary>
    [Export] public string Id { get; set; } = "";

    /// <summary>
    /// Название для интерфейса («Клинок первого рассвета»). Его можно менять когда угодно: сохранение ссылается
    /// на Id. Пустое — интерфейс покажет Id.
    /// </summary>
    [Export] public string DisplayName { get; set; } = "";

    /// <summary>
    /// Свой значок именного предмета, отличный от значка базы. Необязателен: пустой — интерфейс берёт
    /// <see cref="ItemBaseDef.Icon"/> базы (<see cref="ItemDatabaseDef.IconFor"/>). В сохранение и в Core не попадает.
    /// </summary>
    [Export] public Texture2D? Icon { get; set; }

    /// <summary>База: тип предмета и главное свойство. Должна стоять в <see cref="ItemDatabaseDef.Bases"/>.</summary>
    [Export] public ItemBaseDef? Base { get; set; }

    /// <summary>Редкость: по ней цена. В .tres хранится числом (<see cref="Core.Items.Rarity"/>).</summary>
    [Export] public Rarity Rarity { get; set; } = Rarity.Epic;

    /// <summary>Бонусы со значениями на уровне 1, по порядку показа. Бонус с одним Id дважды — ошибка.</summary>
    [Export] public Godot.Collections.Array<NamedAffixDef> Affixes { get; set; } = new();

    /// <summary>
    /// Запись для Core с базой из <see cref="Base"/>. Без базы или с пустым бонусом —
    /// <see cref="InvalidOperationException"/>; неверные значения — исключения конструкторов Core.
    /// </summary>
    public NamedItemSpec ToSpec()
    {
        if (Base == null)
            throw new InvalidOperationException($"Именной {Id}: не задана база.");
        return ToSpec(Base.ToSpec());
    }

    /// <summary>
    /// Запись для Core с уже готовой записью базы: так <see cref="ItemDatabaseDef"/> отдаёт именному тот же объект
    /// <see cref="ItemBaseSpec"/>, что и обычной добыче. Id записи должен совпадать с Id <see cref="Base"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Нет базы, Id базы другой или пустой бонус.</exception>
    public NamedItemSpec ToSpec(ItemBaseSpec itemBase)
    {
        ArgumentNullException.ThrowIfNull(itemBase);
        if (Base == null)
            throw new InvalidOperationException($"Именной {Id}: не задана база.");
        if (itemBase.Id != Base.Id)
            throw new InvalidOperationException($"Именной {Id}: запись базы {itemBase.Id}, а в ресурсе {Base.Id}.");

        // Select — как std::transform в новый список; i — номер элемента для сообщения об ошибке.
        AffixRoll[] affixes = Affixes.Select((def, i) => def?.ToRoll()
            ?? throw new InvalidOperationException($"Именной {Id}: пустой элемент {i} в Affixes.")).ToArray();
        return new NamedItemSpec(Id, itemBase, Rarity, affixes);
    }
}
