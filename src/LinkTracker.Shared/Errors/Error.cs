using System.Text.Json.Serialization;

namespace LinkTracker.Shared.Errors;

public record Error
{
    public string Code { get; }

    public string Message { get; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ErrorType Type { get; }

    public string? InvalidField { get; }

    [JsonConstructor]
    public Error(string code, string message, ErrorType type, string? invalidField = null)
    {
        Code = code;
        Message = message;
        Type = type;
        InvalidField = invalidField;
    }

    public static Failure NotFound(string? code, string message)
        => new Error(code ?? "record.not.found", message, ErrorType.NotFound);

    public static Error Validation(string? code, string message, string? invalidField = null)
        => new Error(code ?? "value.is.invalid", message, ErrorType.Validation, invalidField);

    public static Failure Conflict(string? code, string message)
        => new Error(code ?? "value.is.conflict", message, ErrorType.Conflict);

    public static Failure Forbidden(string? code, string message)
        => new Error(code ?? "access.is.forbidden", message, ErrorType.Forbidden);

    public static Failure Failure(string? code, string message)
        => new Error(code ?? "failure", message, ErrorType.Failure);

    public static Failure Unauthorized(string? code, string message)
        => new Error(code ?? "unauthorized", message, ErrorType.Unauthorized);

    public Failure ToFailure() => this;
}

public enum ErrorType
{
    /// <summary>
    /// Ошибка с валидацией.
    /// </summary>
    Validation,

    /// <summary>
    /// Ошибка ничего не найдено.
    /// </summary>
    NotFound,

    /// <summary>
    /// Ошибка сервера.
    /// </summary>
    Failure,

    /// <summary>
    /// Ошибка недостаточно прав.
    /// </summary>
    Forbidden,

    /// <summary>
    /// Ошибка конфликт.
    /// </summary>
    Conflict,

    /// <summary>
    /// Ошибка авторизации.
    /// </summary>
    Unauthorized,
}