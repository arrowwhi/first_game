using System;
using System.Collections.Generic;
using Game.Core.Save;

namespace Game.App;

/// <summary>
/// Итог <see cref="Session.Load"/>: профиль загружен (возможно, с предупреждениями), файла нет или файл не загрузился.
/// В последнем случае <see cref="Session"/> держит новый профиль, а файл отложил в сторону; файл новее этой сборки
/// он не трогает и запрещает запись (<see cref="Session.IsSaveBlocked"/>).
/// </summary>
public sealed class SessionLoadResult
{
    private static readonly IReadOnlyList<SaveWarning> NoWarnings = Array.Empty<SaveWarning>();

    private SessionLoadResult(
        bool isSuccess,
        bool fileMissing,
        SaveError? error,
        string? errorMessage,
        IReadOnlyList<SaveWarning> warnings,
        string? corruptCopyPath)
    {
        IsSuccess = isSuccess;
        FileMissing = fileMissing;
        Error = error;
        ErrorMessage = errorMessage;
        Warnings = warnings;
        CorruptCopyPath = corruptCopyPath;
    }

    /// <summary>Профиль загружен из файла. Предупреждения при этом возможны.</summary>
    public bool IsSuccess { get; }

    /// <summary>Файла сохранения нет: ничего не загружено и ничего не изменилось.</summary>
    public bool FileMissing { get; }

    /// <summary>Почему файл не загрузился; <c>null</c> при успехе и когда файла нет.</summary>
    public SaveError? Error { get; }

    /// <summary>Текст ошибки для журнала и экрана; <c>null</c> при успехе.</summary>
    public string? ErrorMessage { get; }

    /// <summary>Что пропущено или поправлено при загрузке. Не пусто только при успехе.</summary>
    public IReadOnlyList<SaveWarning> Warnings { get; }

    /// <summary>
    /// Куда отложен файл, который не загрузился (абсолютный путь); <c>null</c>, если файл не откладывался
    /// (в том числе при <see cref="SaveError.UnsupportedVersion"/>) или отложить его не удалось.
    /// </summary>
    public string? CorruptCopyPath { get; }

    internal static SessionLoadResult Loaded(IReadOnlyList<SaveWarning> warnings) =>
        new(true, false, null, null, warnings, null);

    internal static SessionLoadResult Missing(string message) =>
        new(false, true, null, message, NoWarnings, null);

    internal static SessionLoadResult Failed(SaveError error, string message, string? corruptCopyPath) =>
        new(false, false, error, message, NoWarnings, corruptCopyPath);
}
