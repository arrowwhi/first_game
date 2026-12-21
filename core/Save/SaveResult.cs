using System.Diagnostics.CodeAnalysis;

namespace Game.Core.Save;

/// <summary>
/// Итог чтения или восстановления сохранения: либо значение и, возможно, предупреждения, либо ошибка с текстом.
/// Ошибки формата и данных приходят сюда, а не исключениями. Исключения — только на ошибки вызова (<c>null</c>).
/// </summary>
/// <typeparam name="T">Что получено: <see cref="SaveData"/> или профиль героя.</typeparam>
// Ограничение where T : class — как требование «T — указатель на объект»: тогда T? значит «может быть null».
public sealed class SaveResult<T>
    where T : class
{
    private static readonly IReadOnlyList<SaveWarning> NoWarnings = Array.Empty<SaveWarning>();

    private SaveResult(T? value, SaveError? error, string? errorMessage, IReadOnlyList<SaveWarning> warnings)
    {
        Value = value;
        Error = error;
        ErrorMessage = errorMessage;
        Warnings = warnings;
    }

    /// <summary>Результат; <c>null</c> при ошибке.</summary>
    public T? Value { get; }

    /// <summary>Вид ошибки; <c>null</c> при успехе.</summary>
    public SaveError? Error { get; }

    /// <summary>Текст ошибки для журнала; <c>null</c> при успехе.</summary>
    public string? ErrorMessage { get; }

    /// <summary>Что пришлось пропустить или поправить. При ошибке пусто.</summary>
    public IReadOnlyList<SaveWarning> Warnings { get; }

    /// <summary>Значение получено.</summary>
    // Атрибут подсказывает компилятору: после проверки IsSuccess == true свойство Value не null.
    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(ErrorMessage))]
    public bool IsSuccess => Value is not null;

    internal static SaveResult<T> Success(T value, IReadOnlyList<SaveWarning>? warnings = null) =>
        new(value, null, null, warnings ?? NoWarnings);

    internal static SaveResult<T> Failure(SaveError error, string message) =>
        new(null, error, message, NoWarnings);
}
