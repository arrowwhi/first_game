using Game.Core.Items;
using Godot;

namespace Game.Shared;

/// <summary>
/// Цвета предметов из темы <c>shared/ui/ui_theme.tres</c>: редкости, именной предмет, разница в сравнении, золото,
/// рамка пустой ячейки.
/// Сами цвета лежат в теме, в типе <see cref="ThemeType"/>, и правятся в редакторе темы; здесь только имена.
/// Цвет ищется по цепочке тем от узла вверх (своя тема, тема предка, тема проекта), поэтому узел должен быть
/// внутри экрана или виджета с этой темой. У общих виджетов тема назначена корню сцены.
/// </summary>
public static class UiColors
{
    /// <summary>Тип темы, в котором лежат цвета. Это не класс узла, а просто раздел темы.</summary>
    public const string ThemeType = "ItemColors";

    /// <summary>Цвет редкости: рамка ячейки и название в подсказке.</summary>
    public static Color OfRarity(Control context, Rarity rarity) => context.GetThemeColor(RarityKey(rarity), ThemeType);

    /// <summary>Цвет именного предмета (имя в теме <c>named</c>): перекрывает цвет редкости.</summary>
    public static Color Named(Control context) => context.GetThemeColor("named", ThemeType);

    /// <summary>Цвет предмета: у именного — <see cref="Named"/>, у обычного — цвет его редкости.</summary>
    public static Color OfItem(Control context, ItemInstance item) =>
        item.IsNamed ? Named(context) : OfRarity(context, item.Rarity);

    /// <summary>
    /// Насколько значок предмета светлее цвета предмета: 0 — ровно цвет редкости, 1 — белый. Оформление.
    /// </summary>
    public const float IconWhiteness = 0.35f;

    /// <summary>
    /// Подкраска белого значка предмета (<c>SelfModulate</c>): цвет предмета (<see cref="OfItem"/>), высветленный
    /// к белому на <see cref="IconWhiteness"/>. Редкость видна по самому рисунку, а тёмные цвета («редкий» синий)
    /// не тонут в тёмном фоне ячейки. Один цвет у ячейки и у подсказки.
    /// </summary>
    public static Color IconTint(Control context, ItemInstance item) =>
        OfItem(context, item).Lerp(Colors.White, IconWhiteness);

    /// <summary>Цвет разницы в сравнении по знаку: больше нуля — лучше, меньше — хуже, ноль — без изменений.</summary>
    public static Color Delta(Control context, int sign) =>
        context.GetThemeColor(sign > 0 ? "better" : sign < 0 ? "worse" : "same", ThemeType);

    /// <summary>Цвет золота: монета и сумма.</summary>
    public static Color Gold(Control context) => context.GetThemeColor("gold", ThemeType);

    /// <summary>Цвет рамки пустой ячейки.</summary>
    public static Color EmptyBorder(Control context) => context.GetThemeColor("empty_border", ThemeType);

    /// <summary>Имя цвета редкости в теме: common, uncommon, rare, epic.</summary>
    public static string RarityKey(Rarity rarity) => rarity switch
    {
        Rarity.Common => "common",
        Rarity.Uncommon => "uncommon",
        Rarity.Rare => "rare",
        Rarity.Epic => "epic",
        _ => "common",
    };
}
