namespace Game.Core.Save;

/// <summary>
/// Почему сохранение не загрузилось целиком. Числа явные, как у остальных перечислений:
/// значения не переставлять и не переиспользовать.
/// </summary>
public enum SaveError
{
    /// <summary>Файл не читается как сохранение: битый JSON, неверные типы полей или заведомо неверные значения.</summary>
    Corrupted = 1,

    /// <summary>Версия формата новее, чем умеет эта сборка игры.</summary>
    UnsupportedVersion = 2,

    /// <summary>Нет обязательного поля.</summary>
    MissingField = 3,
}
